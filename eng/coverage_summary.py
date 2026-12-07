"""Summarize Cobertura coverage for the product and generator assemblies."""
import argparse
from pathlib import Path
import re
import xml.etree.ElementTree as ET

ASSEMBLIES = {"StructuralInspection", "StructuralInspection.Generator"}

def summarize(path: Path) -> str:
    root = ET.parse(path).getroot()
    out = ["# カバレッジ（製品・Generator）", "",
           "| Assembly | Line | Branch |",
           "|---|---:|---:|"]
    gaps = []
    seen = set()
    for package in root.findall("./packages/package"):
        name = package.attrib["name"]
        if name not in ASSEMBLIES:
            continue
        seen.add(name)
        out.append(f"| {name} | {float(package.attrib['line-rate']):.1%} | {float(package.attrib['branch-rate']):.1%} |")
        # Coverlet may split a source file into multiple classes. Aggregate
        # by source location, avoiding double counting duplicate line records.
        files = {}
        for cls in package.findall("./classes/class"):
            source = cls.attrib["filename"].replace("\\", "/")
            lines = files.setdefault(source, {})
            for line in cls.findall("./lines/line"):
                number = int(line.attrib["number"])
                hits = int(line.attrib["hits"])
                counts = re.search(r"\((\d+)/(\d+)\)", line.attrib.get("condition-coverage", ""))
                covered, total = map(int, counts.groups()) if counts else (0, 0)
                previous = lines.get(number, (0, 0, 0))
                lines[number] = (max(hits, previous[0]), max(covered, previous[1]), max(total, previous[2]))
        for source, lines in files.items():
            missing_lines = [n for n, (hits, _, _) in lines.items() if hits == 0]
            missing_branches = [(n, total-covered) for n, (_, covered, total) in lines.items() if total > covered]
            gaps.append((sum(m for _, m in missing_branches), len(missing_lines), name, source, sorted(missing_branches), sorted(missing_lines)))
    missing = ASSEMBLIES - seen
    if missing:
        raise ValueError(f"Missing expected assemblies: {sorted(missing)}")
    out += ["", "## 未検証箇所の優先レビュー（上位20ファイル）", "",
            "| Assembly | File | 未検証分岐（概算） | 未実行行 | 分岐の行番号（先頭12件） |",
            "|---|---|---:|---:|---|"]
    for branch_count, line_count, name, source, branches, _ in sorted(gaps, reverse=True)[:20]:
        if not branch_count and not line_count:
            continue
        out.append(f"| {name} | {source} | {branch_count} | {line_count} | {', '.join(str(n) for n, _ in branches[:12])} |")
    out += ["", "Assembly単位の割合はCoberturaの集計値。ファイル別分岐は同一行を集約した概算であり、厳密な分岐数・仕様網羅性ではない。生成コード・コンパイラ生成分岐も含み得る。未検証の意味論を優先してレビューする。"]
    return "\n".join(out)

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("report", type=Path)
    args = parser.parse_args()
    print(summarize(args.report))
