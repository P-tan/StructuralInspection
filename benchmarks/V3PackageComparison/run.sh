#!/usr/bin/env bash
set -euo pipefail
# 公開済みv2.0.0と今回packしたv3を、同じモデル・同じrunnerで比較する。
root="$(cd "$(dirname "$0")/../.." && pwd)"
version="${1:?current package version required}"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir -p "$work/feed"
gh release download v2.0.0 --repo P-tan/StructuralInspection --pattern StructuralInspection.2.0.0.nupkg --pattern SHA256SUMS.txt --dir "$work/feed"
(cd "$work/feed" && sha256sum -c SHA256SUMS.txt && echo "f43932527ab13d9bb4c709b9a36967d11bc77926438f36976a217d4f55e336a3  StructuralInspection.2.0.0.nupkg" | sha256sum -c -)
cp "$root/artifacts/StructuralInspection.$version.nupkg" "$work/feed/"
cat > "$work/nuget.config" <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$work/feed" />
    <add key="github" value="https://nuget.pkg.github.com/P-tan/index.json" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="StructuralInspection" /></packageSource>
    <packageSource key="github"><package pattern="ValueCollections" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML
export NUGET_PACKAGES="$work/packages"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
for generation in v2 v3; do
    dir="$work/$generation"
    mkdir -p "$dir"
    if [[ "$generation" == v2 ]]; then package=2.0.0; define=V2; else package="$version"; define="V2;V3"; fi
    cp "$root/benchmarks/V3PackageComparison/Program.cs" "$dir/"
    cat > "$dir/Consumer.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <DefineConstants>$define</DefineConstants>
    <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="StructuralInspection" Version="[$package]" />
  </ItemGroup>
</Project>
XML
    dotnet restore "$dir/Consumer.csproj" --configfile "$work/nuget.config" -warnaserror >&2
    start=$(date +%s%N)
    dotnet build "$dir/Consumer.csproj" -c Release --no-restore -warnaserror --disable-build-servers >&2
    end=$(date +%s%N)
    echo
    echo "## $generation ($package)"
    echo "クリーンReleaseビルド実時間 (ms): $(((end-start)/1000000))"
    echo "生成ソース総バイト数: $(find "$dir/obj" -type f -name 'StructuralInspection.g.cs' -printf '%s\n' | awk '{s+=$1} END{print s+0}')"
    echo "Consumer DLL バイト数: $(stat -c %s "$dir/bin/Release/net10.0/Consumer.dll")"
done

# Same built consumers, two sizes, reverse order in the larger case.
for size in 4096 16384; do
    if [[ "$size" == 4096 ]]; then order=(v2 v3); else order=(v3 v2); fi
    for generation in "${order[@]}"; do
        echo
        echo "## $generation (N=$size)"
        dotnet "$work/$generation/bin/Release/net10.0/Consumer.dll" "$size"
    done
done

# Isolated Inspect: same built consumers, fresh processes, ABBA order.
# No performance threshold; preserve each run for comparison.
for generation in v2 v3 v3 v2; do
    echo
    echo "## Isolated Inspect ($generation)"
    dotnet "$work/$generation/bin/Release/net10.0/Consumer.dll" --inspect-only
done
