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
with zipfile.ZipFile(args.package) as archive:
    for source, target in (
        ("skills/structuralinspection/SKILL.md", "SKILL.md"),
        ("skills/structuralinspection/references/contracts.md", "contracts.md"),
    ):
        (args.destination / target).write_bytes(archive.read(source))
root = Path(__file__).parent
if args.task == "advanced":
    root = root / "advanced"
(args.destination / "task.txt").write_bytes((root / "task.txt").read_bytes())
metadata = {
    "task": args.task,
    "package_sha256": hashlib.sha256(args.package.read_bytes()).hexdigest(),
    "documents": {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(args.destination.iterdir())},
}
(args.destination / "metadata.json").write_text(json.dumps(metadata, indent=2), encoding="utf-8")
matrix = {"include": [{"condition": condition, "trial": trial}
                      for trial in range(1, args.repetitions+1)
                      for condition in ("control", "skill")]}
print(json.dumps(matrix, separators=(",", ":")))
