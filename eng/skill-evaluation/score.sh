#!/usr/bin/env bash
# Score a fixed candidate with a trusted project and evaluator. No AI-generated project files.
set -euo pipefail
candidate=$1
package_dir=$(realpath "$2")
results=$(realpath -m "$3")
root=$(cd "$(dirname "$0")"; pwd)
case "${4:-basic}" in
  basic) ;;
  advanced) root="$root/advanced" ;;
  *) echo "Unknown evaluation task" >&2; exit 2 ;;
esac
mkdir -p "$results"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$work/input" "$work/build" "$work/cache"
cp "$root/Score.cs" "$work/input/Score.cs"
if [[ -f "$root/Fixture.cs" ]]; then
    cp "$root/Fixture.cs" "$work/input/Fixture.cs"
    cp "$root"/Labels*.resx "$work/build/"
fi
# Permit raw source or exactly one fenced C# block, never evaluate model-supplied shell.
python3 - "$candidate" "$work/input/Solution.cs" <<'PY'
import pathlib, re, sys
source=pathlib.Path(sys.argv[1]).read_text(encoding="utf-8").strip()
if source.startswith("```"):
    m=re.fullmatch(r"```(?:csharp|cs|c#)?\s*\n(.*?)\n```",source,re.S|re.I)
    if not m: raise SystemExit("Invalid candidate format")
    source=m.group(1)
if not source or len(source)>100_000:
    raise SystemExit("Missing or oversized source")
pathlib.Path(sys.argv[2]).write_text(source,encoding="utf-8")
PY
version=$(find "$package_dir" -maxdepth 1 -name 'StructuralInspection.*.nupkg' -printf '%f\n' | sed -E 's/^StructuralInspection\.(.*)\.nupkg$/\1/')
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[a-z0-9.-]+)?$ ]]
cat > "$work/build/Evaluation.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <AssemblyName>SkillEvaluation</AssemblyName>
    <RootNamespace>SkillEvaluation</RootNamespace>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="StructuralInspection" Version="[$version]" />
    <Compile Include="/input/Score.cs" />
    <Compile Include="/input/Solution.cs" />
    <Compile Include="/input/Fixture.cs" Condition="Exists('/input/Fixture.cs')" />
  </ItemGroup>
</Project>
XML
cat > "$work/build/NuGet.Config" <<'XML'
<configuration>
  <packageSources><clear/><add key="candidate" value="/packages"/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources>
  <packageSourceMapping><packageSource key="candidate"><package pattern="StructuralInspection"/></packageSource><packageSource key="nuget.org"><package pattern="*"/></packageSource></packageSourceMapping>
</configuration>
XML
# Restore trusted csproj before mounting model output. No repository checkout or credentials in container.
common=(--rm --user "$(id -u):$(id -g)" --cap-drop ALL --security-opt no-new-privileges --read-only --tmpfs /tmp:rw,exec --memory=5g --cpus=2 --pids-limit=256 -e HOME=/tmp -e DOTNET_CLI_HOME=/tmp -e NUGET_PACKAGES=/cache -e DOTNET_NOLOGO=1 -v "$work/build:/work" -w /work)
timeout 300 docker run "${common[@]}" -v "$package_dir:/packages:ro" -v "$work/cache:/cache" skill-evaluation-sdk dotnet restore Evaluation.csproj -r linux-x64 -p:PublishAot=true --configfile NuGet.Config -warnaserror >"$results/restore.log" 2>&1
# The candidate and grader are both read-only; no network or credentials, no repo or package mount.
isolated=( "${common[@]}" --network none -v "$work/input:/input:ro" -v "$work/cache:/cache:ro" )
status=0
if timeout 180 docker run "${isolated[@]}" skill-evaluation-sdk dotnet build Evaluation.csproj -c Release -r linux-x64 --no-restore -warnaserror >"$results/build.log" 2>&1; then
    echo 'build=PASS' >"$results/status.txt"
    if timeout 60 docker run "${isolated[@]}" skill-evaluation-sdk dotnet bin/Release/net10.0/linux-x64/SkillEvaluation.dll >"$results/checks.log" 2>&1; then
        echo 'functional=PASS' >>"$results/status.txt"
    else
        echo 'functional=FAIL' >>"$results/status.txt"; status=1
    fi
    if timeout 300 docker run "${isolated[@]}" skill-evaluation-sdk dotnet publish Evaluation.csproj -c Release -r linux-x64 --no-restore -p:PublishAot=true -p:DefineConstants=NATIVE_AOT_PROBE -warnaserror -o /work/native >"$results/aot-build.log" 2>&1 &&
       timeout 60 docker run "${isolated[@]}" skill-evaluation-sdk /work/native/SkillEvaluation >"$results/aot-checks.log" 2>&1; then
        echo 'aot=PASS' >>"$results/status.txt"
    else
        echo 'aot=FAIL' >>"$results/status.txt"; status=1
    fi
else
    echo 'build=FAIL' >"$results/status.txt"; status=1
fi
cat "$results/status.txt"
exit "$status"
