"""Compare two independent ABBA runs without turning runner noise into a test failure."""
import math
from pathlib import Path
import subprocess
import sys

CASES = ("keyed-none", "keyed-all", "cached-all", "ByKey", "Where", "All", "report-128")


def parse(output):
    samples = {}
    for line in output.splitlines():
        name, elapsed, allocated = line.split()
        values = float(elapsed), int(allocated)
        if name in samples or not math.isfinite(values[0]) or min(values) < 0:
            raise ValueError(f"Invalid performance sample: {line}")
        samples[name] = values
    if set(samples) != set(CASES):
        raise ValueError(f"Missing or unexpected cases: {set(samples) ^ set(CASES)}")
    return samples


def slower(baseline, candidate, factor, floor):
    # Require both new measurements to exceed both reference measurements.
    previous = max(baseline)
    return min(candidate) > max(previous * factor, previous + floor)


def review(a, b, c, d):
    print()
    print("## Release review (N=4096, report N=128)")
    print("| Case | Base µs | New µs | Base B | New B | Review |")
    print("|---|---:|---:|---:|---:|---|")
    for case in CASES:
        base_time, base_bytes = zip(a[case], d[case])
        new_time, new_bytes = zip(b[case], c[case])
        findings = []
        if slower(base_time, new_time, 1.20, 5):
            findings.append("time")
        if slower(base_bytes, new_bytes, 1.05, 1024):
            findings.append("allocation")
        for finding in findings:
            print(f"::warning::Possible {finding} regression in {case}", file=sys.stderr)
        pairs = " | ".join(f"{x} / {y}" for x, y in (base_time, new_time, base_bytes, new_bytes))
        print(f"| {case} | {pairs} | {', '.join(findings) or '—'} |")


if __name__ == "__main__":
    root = Path(sys.argv[1])
    def measure(version):
        dll = root / f"consumer-{version}/bin/Release/net10.0/Consumer.dll"
        return parse(subprocess.check_output(["dotnet", str(dll)], text=True))

    review(*(measure(version) for version in ("v3", "v4", "v4", "v3")))
