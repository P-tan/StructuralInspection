#!/usr/bin/env bash
set -euo pipefail
src=$(cd "$(dirname "$0")" && pwd)
repo=$(git -C "$src" rev-parse --show-toplevel)
work=$(mktemp -d)
echo "Working directory: $work" >&2
cd "$work"
for ref in old new; do
    sha=848ede81773c851991d47955ff03566fbe13fc52
    if [[ $ref == new ]]; then sha=4f93c15bfc1f23973d27ec187e53eb48634dcac2; fi
    mkdir -p "$ref"/{repo,app,packages}
    git -C "$repo" archive "$sha" | tar -x -C "$ref/repo"
    (
        cd "$ref"
        cat > nuget.config <<XML
<configuration>
  <packageSources><clear/><add key="local" value="$work/$ref/packages"/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="StructuralInspection"/></packageSource>
    <packageSource key="nuget.org"><package pattern="*"/></packageSource>
  </packageSourceMapping>
</configuration>
XML
        project=repo/src/StructuralInspection/StructuralInspection.csproj
        dotnet restore "$project" --configfile nuget.config -warnaserror >&2
        dotnet pack "$project" -c Release --no-restore -o packages -warnaserror >&2
        export NUGET_PACKAGES="$work/$ref/cache"
        cd app
        cp "$src/Saved.cs.txt" Program.cs
        cat > Saved.csproj <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net10.0;net11.0</TargetFrameworks>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <DefineConstants>PACKAGE_$ref</DefineConstants>
  </PropertyGroup>
  <ItemGroup><PackageReference Include="StructuralInspection" Version="[4.0.0-alpha.1]" /></ItemGroup>
</Project>
XML
        dotnet restore --configfile ../nuget.config -warnaserror >&2
        dotnet build -c Release --no-restore -warnaserror >&2
    )
done
for tfm in net10.0 net11.0; do
    for ref in old new; do
        dotnet "$ref/app/bin/Release/$tfm/Saved.dll" write "$ref-$tfm.json"
        cmp old-net10.0.json "$ref-$tfm.json"
    done
done
for tfm in net10.0 net11.0; do
    for ref in old new; do
        for input in old-*.json new-*.json; do
            dotnet "$ref/app/bin/Release/$tfm/Saved.dll" read "$input"
            echo "OK $ref $tfm <- $input"
        done
    done
done
sha256sum *.json
cat old-net10.0.json; echo
bash "$src/run.sh" "$work/new/packages"
echo 'baseline 848ede8'
bash "$src/run.sh" "$work/old/packages" baseline
