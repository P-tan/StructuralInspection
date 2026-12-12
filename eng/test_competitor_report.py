import csv
import runpy
import unittest
from decimal import Decimal
from pathlib import Path
from tempfile import TemporaryDirectory

folder = Path(__file__).resolve().parents[1] / "benchmarks/CompetitorComparison"
report = runpy.run_path(str(folder / "report.py"))


class CompetitorReportTests(unittest.TestCase):
    def test_published_tables_and_csv_follow_measurements(self):
        data = report["recorded"]()
        doc = report["DOC"].read_text(encoding="utf-8")
        self.assertEqual(report["update"](doc, data), doc)
        csv_text = (folder / "v4-relative.csv").read_text(encoding="utf-8")
        self.assertEqual(report["relative_csv"](data), csv_text)
        rows = list(csv.DictReader(csv_text.splitlines()))
        self.assertEqual(len(rows), 160)
        baseline = [r for r in rows if r["Library"] == r["Baseline"]]
        self.assertEqual(len(baseline), 30)
        for row in baseline:
            self.assertEqual(row["TimeRatio"], "1.000000")
            self.assertEqual(row["AllocationRatio"], "1.000000")

    def test_ratio_uses_unrounded_means_for_the_same_operation(self):
        ref = (128, "first", "SI v4 generated", "Any")
        other = (128, "first", "SI v4 reflection", "Any")
        samples = [{ref: (Decimal(2), Decimal(3)), other: (Decimal(4), Decimal(2))},
                   {ref: (Decimal(8), Decimal(7)), other: (Decimal(10), Decimal(3))}]
        self.assertEqual(report["measure"](samples, other, 0), (7, Decimal("1.4")))
        self.assertEqual(report["measure"](samples, other, 1), (Decimal("2.5"), Decimal("0.5")))

    def test_incomplete_or_corrupt_results_fail(self):
        rows = [(*key, "2", "1", "3", "10") for key in report["CASES"]]
        self.assertEqual(len(report["collect"](rows)), 160)
        for bad in [rows[1:], rows + rows[:1], [(*rows[0][:4], "4", "1", "3", "10")] + rows[1:],
                    [(*rows[0][:4], "NaN", "1", "3", "10")] + rows[1:]]:
            with self.assertRaises(ValueError):
                report["collect"](bad)

    def test_repeated_forward_run_cannot_replace_reverse(self):
        with TemporaryDirectory() as path:
            directory = Path(path)
            (directory / "dependencies.json").write_bytes((folder / "dependencies.json").read_bytes())
            header = f'# Competitor comparison: .NET {report["PIN"]["runtime"]}, test\n'
            lines = [f"| {n} | {case} | {name} | {op} | 2 | 1 | 3 | 10 |\n"
                     for n, case, name, op in report["CASES"]]
            for order in ("forward", "reverse"):
                (directory / f"{order}.md").write_text(header + "".join(lines), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "Unexpected reverse"):
                report["rerun"](directory)
