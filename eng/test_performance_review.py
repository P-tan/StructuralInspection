import io
import runpy
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

module = runpy.run_path(str(Path(__file__).resolve().parents[1] / "benchmarks/V4PairedComparison/review.py"))
CASES, parse, review = module["CASES"], module["parse"], module["review"]


class PerformanceReviewTests(unittest.TestCase):
    def test_incomplete_or_invalid_measurement(self):
        lines = [f"{case} 150.0 7000" for case in CASES]
        for bad in (lines[:-1], lines + lines[:1], lines + ["unexpected 1 2"],
                    lines[:-1] + ["report-128 nan 1"], lines[:-1] + ["report-128 1 -1"], ["All 1"]):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                parse("\n".join(bad))

    def test_only_repeatable_increases_are_reported(self):
        def sample(time, size):
            return parse("\n".join(f"{case} {time} {size}" for case in CASES))

        reference = sample(100, 40000)
        candidate = sample(130, 44000)
        for a, b, c, d, expected in (
            (reference, reference, reference, reference, 0),
            (candidate, reference, reference, candidate, 0),
            (reference, candidate, reference, reference, 0),
            (reference, candidate, candidate, candidate, 0),
            (reference, sample(120, 42000), candidate, reference, 0),
            (sample(1, 0), sample(3, 32), sample(4, 32), sample(1, 0), 0),
            (reference, candidate, candidate, reference, 2 * len(CASES)),
        ):
            warnings = io.StringIO()
            with self.subTest(b=b, c=c), redirect_stderr(warnings), redirect_stdout(io.StringIO()):
                review(a, b, c, d)
                self.assertEqual(expected, warnings.getvalue().count("::warning::"))
