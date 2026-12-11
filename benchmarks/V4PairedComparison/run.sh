#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
baseline=df30e847e83b625880810cf7da89ccc991d2a375
work="$(mktemp -d)"
trap 'git -C "$root" worktree remove --force "$work/v3" >/dev/null 2>&1 || true; rm -rf "$work"' EXIT
git -C "$root" worktree add --detach "$work/v3" "$baseline" >&2
echo "Baseline commit: $baseline"
echo "Candidate commit: $(git -C "$root" rev-parse HEAD)"
echo "SDK: $(dotnet --version)"
for version in v3 v4; do
    if [[ "$version" == v3 ]]; then src="$work/v3"; define="V3"; else src="$root"; define="V4"; fi
    dir="$work/consumer-$version"
    mkdir -p "$dir"
    cp "$root/benchmarks/V4PairedComparison/Program.cs" "$dir/"
    cat > "$dir/Consumer.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <DefineConstants>$define</DefineConstants>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$src/src/StructuralInspection/StructuralInspection.csproj" />
    <ProjectReference Include="$src/src/StructuralInspection.Generator/StructuralInspection.Generator.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
  </ItemGroup>
</Project>
XML
    dotnet build "$dir/Consumer.csproj" -c Release -warnaserror >&2
done
# Same runner, independent processes; ABBA order limits drift.
for size in 4096 16384; do
    if [[ "$size" == 4096 ]]; then order=(v3 v4 v4 v3); else order=(v4 v3 v3 v4); fi
    for version in "${order[@]}"; do
        echo
        echo "## $version (N=$size)"
        dotnet "$work/consumer-$version/bin/Release/net10.0/Consumer.dll" "$size"
    done
done
