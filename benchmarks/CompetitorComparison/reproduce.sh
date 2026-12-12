#!/usr/bin/env bash
# Rebuild the archived revision and check NuGet's resolved content hashes before measuring.
set -euo pipefail
if [[ $# != 1 ]]; then
    echo "Usage: bash $0 <new-output-dir>" >&2
    exit 2
fi
here=$(cd "$(dirname "$0")" && pwd)
manifest="$here/dependencies.json"
mkdir -- "$1"
out=$(cd "$1" && pwd)
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT

read -r commit sdk runtime < <(python3 - "$manifest" "$work/global.json" <<'PY'
import json, sys
from pathlib import Path
pins = json.loads(Path(sys.argv[1]).read_text())
Path(sys.argv[2]).write_text(json.dumps({"sdk": {"version": pins["sdk"], "rollForward": "disable"}}))
print(pins["commit"], pins["sdk"], pins["runtime"])
PY
)
git -C "$here/../.." archive "$commit" | tar -x -C "$work"
cd "$work"
[[ $(dotnet --version) == "$sdk" ]]
dotnet --list-runtimes | grep -F "Microsoft.NETCore.App $runtime ["
project=benchmarks/CompetitorComparison
# The archived repository also lists a private legacy source, unused by these projects.
cat > comparison.config <<'XML'
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
XML
dotnet restore "$project" --configfile comparison.config -warnaserror
python3 - "$manifest" <<'PY'
import json, sys
from pathlib import Path
pins = json.loads(Path(sys.argv[1]).read_text())
packages = {}
for project in ("src/StructuralInspection", "src/StructuralInspection.Generator",
                "benchmarks/CompetitorComparison"):
    assets = json.loads((Path(project) / "obj/project.assets.json").read_text())
    if assets["project"]["version"] != pins["siVersion"]:
        raise SystemExit(f"Version mismatch: {project}")
    for key, item in assets["libraries"].items():
        if item["type"] == "package":
            if item["sha512"] != pins["packages"].get(key):
                raise SystemExit(f"Unexpected package or content hash: {key}")
            packages[key] = item["sha512"]
if packages != pins["packages"]:
    raise SystemExit(f"Missing packages: {sorted(pins['packages'].keys() - packages.keys())}")
PY

dotnet build "$project" -c Release --no-restore -warnaserror
dll="$project/bin/Release/net10.0/CompetitorComparison.dll"
dotnet --fx-version "$runtime" "$dll" > "$out/forward.md"
dotnet --fx-version "$runtime" "$dll" --reverse > "$out/reverse.md"
cp "$manifest" "$out/dependencies.json"
