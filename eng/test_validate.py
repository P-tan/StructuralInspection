import unittest
from validate import parse, precedence, baseline_for

class VersionTests(unittest.TestCase):
    def test_canonical_versions(self):
        for valid in ("0.0.0", "1.0.0", "1.2.3-rc.1", "1.2.3-alpha-beta"):
            parse(valid)
        for invalid in ("1", "01.2.3", "1.2.3-rc.01", "1.2.3-rc..1", "1.2.3+meta", "1.2.3-RC", "1.2.3.4"):
            with self.assertRaises(SystemExit):
                parse(invalid)

    def test_precedence(self):
        ordered = ["1.0.0-alpha", "1.0.0-alpha.1", "1.0.0-alpha.beta", "1.0.0-beta",
                   "1.0.0-beta.2", "1.0.0-beta.11", "1.0.0-rc.1", "1.0.0", "1.0.1", "1.1.0"]
        self.assertEqual(ordered, sorted(reversed(ordered), key=precedence))
        with self.assertRaises(SystemExit):
            baseline_for("1.0.0-rc.2", ["v1.0.0-rc.11"])
        with self.assertRaises(SystemExit):
            baseline_for("1.0.0-rc.9", ["v1.0.0"])

    def test_baseline(self):
        tags = ["v0.3.0", "v1.0.0", "v1.1.0", "v1.1.1-rc.1"]
        self.assertEqual("1.1.0", baseline_for("1.1.1", tags))
        self.assertEqual("1.1.0", baseline_for("1.2.0", tags))
        self.assertIsNone(baseline_for("2.0.0", tags))
        self.assertEqual("1.0.0", baseline_for("1.1.0", tags[:-1], exclude_current=True))
        self.assertEqual("0.3.0", baseline_for("0.3.0", ["v0.3.0"]))
        self.assertIsNone(baseline_for("0.4.0", ["v0.3.0"]))
        self.assertIsNone(baseline_for("1.0.0", ["v0.3.0", "v1.0.0"], exclude_current=True))

if __name__ == "__main__":
    unittest.main()
