"""Aggregate fixed trial counts, retaining missing/failed generations in denominators."""
import argparse
from pathlib import Path
import re
import statistics

p = argparse.ArgumentParser()
p.add_argument("scores", type=Path)
p.add_argument("candidates", type=Path)
p.add_argument("repetitions", type=int, choices=(1, 3))
p.add_argument('--task', choices=('basic','advanced'), default='basic')
a = p.parse_args()
functional = ('presence_and_cache', 'comparison', 'projection_reuse', 'hidden_change',
              'flatten', 'keyed_display', 'value_and_collision')
if a.task == 'advanced':
    functional = tuple((Path(__file__).parent / 'advanced' / 'checks.txt').read_text().split())
print("| Condition | Generated | Built | Functional | Declarative | Native AOT | Median generation seconds |")
print("|---|---:|---:|---:|---:|---:|---:|")
versions = set()
models = set()
metadata = set()
for condition in ("control", "skill"):
    counts = dict.fromkeys(("generated", "built", "functional", "declarative", "aot"), 0)
    times = []
    for trial in range(1, a.repetitions + 1):
        name = f"candidate-{condition}-{trial}"
        c = a.candidates / name
        s = a.scores / name
        def read(path):
            return path.read_text(encoding="utf-8", errors="replace") if path.is_file() else ""
        generation = read(c / "generation.txt")
        status = set(read(s / "status.txt").splitlines())
        checks = set(read(s / "checks.log").splitlines())
        for dest, path in ((versions, c / "cli-version.txt"), (models, c / "model.txt"),
                           (metadata, c / "metadata.json")):
            value = read(path).strip()
            if value:
                dest.add(value)
        if "exit=0" in generation.splitlines():
            counts["generated"] += 1
            m = re.search(r"^seconds=(\d+)$", generation, re.M)
            if m:
                times.append(int(m.group(1)))
        counts["built"] += "build=PASS" in status
        counts["functional"] += all(f"CHECK {name} PASS" in checks for name in functional)
        counts["declarative"] += "CHECK declarative_contract PASS" in checks
        counts["aot"] += "aot=PASS" in status
    print("| " + condition + " | " + " | ".join(f"{v}/{a.repetitions}" for v in counts.values())
          + " | " + (str(statistics.median(times)) if times else "n/a") + " |")
if any(len(x) != 1 for x in (versions, models, metadata)):
    print("\n**Warning:** inconsistent or unavailable CLI version, model, or material metadata; do not interpret as a controlled comparison.")
if models & {"auto", "default"}:
    print("\n**Model:** automatic routing or CLI default requested. Actual selected model(s) and cost not independently verified; not a model-pinned comparison.")
print("\n**Budget:** the current manual workflow requests 30 AI Credits/session (soft limit); actual consumption and charge are not verified.")
print("\nCounts use all scheduled trials; missing results remain failures, not excluded samples. This is a small pilot, not proof of statistical superiority.")
