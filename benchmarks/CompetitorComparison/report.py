"""Rebuild the published comparison or summarize an isolated, pinned rerun."""
import argparse
import csv
import io
import json
from decimal import Decimal
from pathlib import Path

HERE = Path(__file__).resolve().parent
DOC = HERE.parents[1] / "docs/v4-competitors.md"
PIN = json.loads((HERE / "dependencies.json").read_text(encoding="utf-8"))
BASE = "SI v4 generated"
AQUA = "aqua-graphcompare"
NAMES = {BASE: "SI v4 生成", "SI v4 reflection": "SI v4 Reflection",
         "CompareNETObjects": "CompareNETObjects", "SmartObjectDiffKit": "SmartObjectDiffKit",
         "ObjectDiff.NET": "ObjectDiff.Net", AQUA: AQUA}
SCENARIOS = ("none", "first", "last", "sparse", "all")
CASES = [(n, scenario, name, operation)
         for n in (128, 1024, 4096) for scenario in SCENARIOS for name in NAMES
         if n == 128 or name != AQUA for operation in ("Full", "Any")]
SUMMARY = [(4096, "none", "Full", "変更なし"),
           (4096, "sparse", "Full", "410 件変更"),
           (4096, "all", "Full", "全変更"),
           (4096, "first", "Any", "先頭変更・有無"),
           (128, "all", "Full", "128 行・全変更")]
FIELDS = ("MedianUs", "MinUs", "MaxUs", "AllocatedBytes")
PACKAGES = dict(key.split("/") for key in PIN["packages"])


def version(name):
    return PIN["siVersion"] if name.startswith("SI ") else PACKAGES[NAMES[name]]


def versions():
    packages = "、".join(f"[{name} {PACKAGES[name]}](https://www.nuget.org/packages/{name}/{PACKAGES[name]})"
                         for name in NAMES.values() if name in PACKAGES)
    return (f'**SI v4 = StructuralInspection {PIN["siVersion"]}** '
            f'（[ソース {PIN["commit"][:7]}](https://github.com/P-tan/StructuralInspection/commit/{PIN["commit"]})）。'
            f'比較対象は {packages}。')


def collect(rows):
    result = {}
    for n, scenario, name, operation, median, low, high, size in rows:
        key = int(n), scenario, name, operation
        values = tuple(map(Decimal, (median, low, high, size)))
        mid, minimum, maximum, allocated = values
        if (key in result or not all(v.is_finite() for v in values)
                or not 0 < minimum <= mid <= maximum or allocated < 0):
            raise ValueError(f"Duplicate or invalid measurement: {key}")
        result[key] = mid, allocated
    if result.keys() != set(CASES):
        raise ValueError(f"Unexpected or missing cases: {result.keys() ^ set(CASES)}")
    return result


def recorded():
    with (HERE / "v4-measurements.csv").open(encoding="utf-8", newline="") as stream:
        rows = list(csv.DictReader(stream))
    return [collect([r["N"], r["Scenario"], r["Library"], r["Operation"],
                     *(r[order + field] for field in FIELDS)] for r in rows)
            for order in ("Forward", "Reverse")]


def rerun(directory):
    if directory.resolve() == HERE or json.loads((directory / "dependencies.json").read_text(encoding="utf-8")) != PIN:
        raise ValueError("Use a separate output directory with the recorded dependencies")
    def read(order):
        text = (directory / f"{order}.md").read_text(encoding="utf-8")
        if not text.startswith(f'# Competitor comparison: .NET {PIN["runtime"]},'):
            raise ValueError("Unexpected runtime")
        first = BASE if order == "forward" else "ObjectDiff.NET"
        rows = []
        for line in text.splitlines():
            if not line.startswith("| ") or line.startswith("| N |"):
                continue
            cells = [cell.strip() for cell in line.strip("|").split("|")]
            if len(cells) != 8 or (not rows and cells[2] != first):
                raise ValueError(f"Unexpected {order} measurement: {line}")
            if cells[2] == AQUA and cells[0] in ("1024", "4096") and cells[3].startswith("SKIPPED"):
                continue
            rows.append(cells)
        return collect(rows)
    return [read("forward"), read("reverse")]


def measure(samples, key, metric):
    n, scenario, _, operation = key
    reference = n, scenario, BASE, operation
    total = sum(s[key][metric] for s in samples)
    denominator = sum(s[reference][metric] for s in samples)
    if not denominator:
        raise ValueError(f"Zero SI baseline: {reference}")
    return total / len(samples), total / denominator


def relative_csv(samples):
    stream = io.StringIO()
    writer = csv.writer(stream, lineterminator="\n")
    writer.writerow(["N", "Scenario", "Library", "Version", "Operation", "MeanMedianUs",
                     "TimeRatio", "MeanAllocatedBytes", "AllocationRatio", "Baseline", "SIVersion", "SICommit"])
    for key in CASES:
        n, scenario, name, operation = key
        us, time_ratio = measure(samples, key, 0)
        size, size_ratio = measure(samples, key, 1)
        writer.writerow([n, scenario, name, version(name), operation, us, f"{time_ratio:.6f}",
                         size, f"{size_ratio:.6f}", BASE, PIN["siVersion"], PIN["commit"]])
    return stream.getvalue()


def summary(samples):
    lines = []
    for metric, unit, divisor in ((0, "所要時間（ms）", 1000), (1, "割当量（MB）", 1000000)):
        lines.extend([f"### {unit}", "", "| 実装 | " + " | ".join(c[3] for c in SUMMARY) + " |",
                      "|---|" + "---:|" * len(SUMMARY)])
        for name, label in NAMES.items():
            cells = []
            for n, scenario, operation, _ in SUMMARY:
                key = n, scenario, name, operation
                if key not in samples[0]:
                    cells.append("—")
                    continue
                absolute, ratio = measure(samples, key, metric)
                cells.append(f"{absolute / divisor:.3f} ({ratio:.2f}×)")
            lines.append(f'| {"**" + label + "**" if name == BASE else label} | ' + " | ".join(cells) + " |")
        lines.append("")
    return "\n".join(lines).rstrip()


def detail(samples):
    def span(key, index, divisor):
        lo, hi = (f"{value:.2f}" for value in sorted(s[key][index] / divisor for s in samples))
        return lo if lo == hi else f"{lo}–{hi}"

    lines = []
    for title, n, op, scenarios in (
        ("4,096 行の全差分取得", 4096, "Full", ("none", "sparse", "all")),
        ("4,096 行の変更の有無", 4096, "Any", ("none", "first", "last")),
        ("128 行の全差分取得", 128, "Full", ("none", "all")),
    ):
        titles = {"none": "無変更", "sparse": "410 件変更", "all": "全変更",
                  "first": "先頭だけ変更", "last": "末尾だけ変更"}
        lines.extend([f"### {title}", "", "| 実装 | " + " | ".join(titles[s] for s in scenarios) + " |",
                      "|---|" + "---:|" * len(scenarios)])
        for name, label in NAMES.items():
            if (n, scenarios[0], name, op) not in samples[0]:
                continue
            keys = [(n, scenario, name, op) for scenario in scenarios]
            cells = [f"{span(k, 0, 1000)} / {span(k, 1, 1000000)}" for k in keys]
            lines.append(f"| {label} | " + " | ".join(cells) + " |")
        lines.append("")
    return "\n".join(lines).rstrip()


def update(doc, samples):
    for section, rendered in (("versions", versions()), ("summary", summary(samples)), ("detail", detail(samples))):
        start, end = f"<!-- {section} -->", f"<!-- /{section} -->"
        if doc.count(start) != 1 or doc.count(end) != 1:
            raise ValueError(f"Missing or ambiguous {section} markers")
        before, rest = doc.split(start)
        _, after = rest.split(end)
        doc = before + start + "\n" + rendered + "\n" + end + after
    return doc


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    options = parser.add_mutually_exclusive_group()
    options.add_argument("--from-run", type=Path, metavar="DIR")
    options.add_argument("--check", action="store_true")
    args = parser.parse_args()
    if args.from_run:
        samples = rerun(args.from_run)
        report = (f'# 再測定\n\n{versions()}\n\n'
                  '所要時間・割当量の括弧内は SI v4 生成経路を 1.00× とする倍率。'
                  '128 行の列以外は 4,096 行。詳細表は ms / MB。\n\n'
                  + summary(samples) + "\n\n" + detail(samples) + "\n")
        outputs = {args.from_run / "summary.md": report,
                   args.from_run / "v4-relative.csv": relative_csv(samples)}
    else:
        samples = recorded()
        outputs = {DOC: update(DOC.read_text(encoding="utf-8"), samples),
                   HERE / "v4-relative.csv": relative_csv(samples)}
    for path, content in outputs.items():
        if args.check:
            if path.read_text(encoding="utf-8") != content:
                raise SystemExit(f"Outdated {path}")
        else:
            path.write_bytes(content.encode("utf-8"))
