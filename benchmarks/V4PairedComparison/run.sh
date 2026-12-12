#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
program=Program.cs
if [[ "${1:-}" == --release ]]; then
    program=Release.cs
    BASELINE_GENERATION=V4
    BASELINE_COMMIT="${BASELINE_COMMIT:-6a88f2b25c8c667082ad337594550acdbb561ccf}"
elif [[ "${1:-}" == --projection ]]; then
    program=Projection.cs
    BASELINE_GENERATION=V4
    BASELINE_COMMIT="${BASELINE_COMMIT:-830d3913e2ad13db112bfc127b85d25947da5d5a}"
fi
baseline="${BASELINE_COMMIT:-df30e847e83b625880810cf7da89ccc991d2a375}"
baseline_generation="${BASELINE_GENERATION:-V3}"
case "$baseline_generation" in V3|V4) ;; *) echo "Unsupported baseline generation" >&2; exit 1;; esac
git -C "$root" rev-parse --verify "$baseline^{commit}" >/dev/null
echo "Baseline API generation: $baseline_generation"
work="$(mktemp -d)"
trap 'git -C "$root" worktree remove --force "$work/v3" >/dev/null 2>&1 || true; rm -rf "$work"' EXIT
git -C "$root" worktree add --detach "$work/v3" "$baseline" >&2
echo "Baseline commit: $baseline"
echo "Candidate commit: $(git -C "$root" rev-parse HEAD)"
echo "SDK: $(dotnet --version)"
for version in v3 v4; do
    if [[ "$version" == v3 ]]; then src="$work/v3"; define="$baseline_generation"; else src="$root"; define="V4"; fi
    dir="$work/consumer-$version"
    mkdir -p "$dir"
    consumer="$root/benchmarks/V4PairedComparison/$program"
    # Adapt only the temporary consumer for older baselines. These APIs changed independently.
    cp "$consumer" "$dir/"
    if [[ "$version" == v3 ]]; then
        runtime="$src/src/StructuralInspection"
        if grep -Fq 'public static Comparison Compare<' "$runtime/ReflectionInspection.cs"; then
            sed -i 's/\.CompareStructure(/.Compare(/g' "$dir/$program"
        fi
        if [[ "$program" == Release.cs ]] && grep -Fq 'public sealed class RepeatBinding' "$runtime/FieldSelection.cs"; then
            sed -i 's/ElementSelector\./RepeatBinding./g' "$dir/$program"
        fi
        if [[ "$program" == Release.cs ]] && grep -Fq ' ExtendElement<' "$runtime/FieldCatalog.cs"; then
            sed -i 's/\.Extend(rows,/.ExtendElement(rows,/g' "$dir/$program"
        fi
    fi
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
if [[ "$program" == Release.cs ]]; then
    python3 "$root/benchmarks/V4PairedComparison/review.py" "$work"
    exit
fi
if [[ "$program" == Projection.cs ]]; then
    projection() {
        local version="$1" label="$2"
        shift 2
        echo
        echo "## $label (N=4096)"
        DOTNET_TieredCompilation=0 dotnet "$work/consumer-$version/bin/Release/net10.0/Consumer.dll" "$@"
    }
    projection v3 baseline
    projection v4 candidate
    projection v4 candidate --reverse
    projection v3 baseline --reverse
    exit
fi
# Same runner, independent processes; ABBA order limits drift.
for size in 4096 16384; do
    if [[ "$size" == 4096 ]]; then order=(v3 v4 v4 v3); else order=(v4 v3 v3 v4); fi
    for version in "${order[@]}"; do
        echo
        label="$version"
        if [[ "$version" == v3 && "$baseline_generation" == V4 ]]; then label=v4-baseline; fi
        echo "## $label (N=$size)"
        dotnet "$work/consumer-$version/bin/Release/net10.0/Consumer.dll" "$size"
    done
done
