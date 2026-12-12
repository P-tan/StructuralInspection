"""Summarize the four per-process medians on each side of the comparison."""
from pathlib import Path
from statistics import median

rows = Path(__file__).with_name("phases.txt").read_text().splitlines()
assert len(rows) == 64
print("| 工程 | 変更前 µs | 変更後 µs | 時間比 | 変更前 B | 変更後 B | 割当比 |")
print("|---|---:|---:|---:|---:|---:|---:|")
for i in range(3, 8):
    case = rows[i].split()[0]
    def medians(version):
        data = [rows[j + i].split() for j in range(0, 64, 8) if rows[j] == version]
        assert len(data) == 4 and all(row[0] == case for row in data)
        return median(float(row[1]) for row in data), median(int(row[2]) for row in data)
    t0, b0 = medians("base")
    t1, b1 = medians("candidate")
    print(f"| {case} | {t0:,.1f} | {t1:,.1f} | {t1/t0:.1%} | {b0:,.0f} | {b1:,.0f} | {b1/b0:.1%} |")
