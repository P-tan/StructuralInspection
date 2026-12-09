#!/usr/bin/env python3
"""Extract only the evaluation materials from the real packed NuGet. Never publish nupkg."""
import argparse
import hashlib
import json
from pathlib import Path
import zipfile

parser = argparse.ArgumentParser()
parser.add_argument("package", type=Path)
parser.add_argument("destination", type=Path)
parser.add_argument("repetitions", type=int, choices=(1, 3))
parser.add_argument('--task', choices=('basic', 'advanced'), default='basic')
args = parser.parse_args()
args.destination.mkdir(parents=True, exist_ok=True)
# Non-interactive blind trials do not simulate navigation or file tools.
# Select only references relevant to the fixed scenario, in stable order.
references = ["entrypoints.md", "source-generator.md", "inspection.md", "results.md", "projection.md", "presentation.md"]
if args.task == "advanced":
    references.append("localization.md")
with zipfile.ZipFile(args.package) as archive:
    (args.destination / "SKILL.md").write_bytes(archive.read("skills/structuralinspection/SKILL.md"))
    reference_dir = args.destination / "references"
    reference_dir.mkdir(exist_ok=True)
    for name in references:
        (reference_dir / name).write_bytes(archive.read("skills/structuralinspection/references/" + name))
root = Path(__file__).parent
if args.task == "advanced":
    root = root / "advanced"
(args.destination / "task.txt").write_bytes((root / "task.txt").read_bytes())
metadata = {
    "task": args.task,
    "package_sha256": hashlib.sha256(args.package.read_bytes()).hexdigest(),
    "documents": {p.relative_to(args.destination).as_posix(): hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(args.destination.rglob("*")) if p.is_file()},
}
(args.destination / "metadata.json").write_text(json.dumps(metadata, indent=2), encoding="utf-8")
matrix = {"include": [{"condition": condition, "trial": trial}
                      for trial in range(1, args.repetitions+1)
                      for condition in ("control", "skill")]}
print(json.dumps(matrix, separators=(",", ":")))
