#!/usr/bin/env bash
# Usage: bash run.sh <absolute directory containing a single locally packed StructuralInspection.nupkg>
set -euo pipefail
source_dir=$(cd "$(dirname "$0")" && pwd)
folder=$(mktemp -d)
cd "$folder"
export NUGET_PACKAGES="$folder/packages"
cat >nuget.config <<XML
<configuration>
  <packageSources><clear/><add key="local" value="$1"/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="StructuralInspection"/></packageSource>
    <packageSource key="nuget.org"><package pattern="*"/></packageSource>
  </packageSourceMapping>
</configuration>
XML
modes=(manual typed)
if [[ ${2:-} == baseline ]]; then modes=(manual); fi
for n in 1 500; do
    for mode in "${modes[@]}"; do
        define=MANUAL
        option=""
        if [[ "$mode" == typed ]]; then define=SI_TYPED_FIELDS; option=', TypedFields = true'; fi
        mkdir "$mode-$n"
        (
            cd "$mode-$n"
            cat > Probe.csproj <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <DefineConstants>$define</DefineConstants>
  </PropertyGroup>
  <ItemGroup><PackageReference Include="StructuralInspection" Version="[4.0.0-alpha.1]" /></ItemGroup>
</Project>
XML
            cp "$source_dir/Program.cs.txt" Program.cs
            {
                echo 'using StructuralInspection;'
                echo "[GenerateFieldCatalog(\"runtime\"$option)] public sealed partial class Model {"
                for ((i=1; i<n; i++)); do echo "public int P$i => throw new InvalidOperationException();"; done
                echo 'public int Amount { get; init; } }'
            } > Model.cs
            dotnet restore --configfile ../nuget.config -warnaserror >&2
            dotnet build -c Release -warnaserror --no-restore >&2
            echo "$mode $n DLL $(stat -c%s bin/Release/net10.0/Probe.dll)"
            for i in 1 2 3; do
                dotnet --fx-version 10.0.16 bin/Release/net10.0/Probe.dll "$n"
            done
        )
    done
done
