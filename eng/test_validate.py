import unittest
import io
import zipfile
from pathlib import Path
from validate import parse, precedence, baseline_for, compatibility_baseline_for, validate_skill, SKILL_FILES, source_baseline_commit, verify_baseline_package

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

    def test_compatibility_starts_at_v3_without_requiring_legacy_assets(self):
        tags = ["v1.0.0", "v2.0.0"]
        self.assertIsNone(compatibility_baseline_for("2.0.0", tags, 3))
        self.assertIsNone(compatibility_baseline_for("3.0.0-rc.1", tags, 3))
        self.assertEqual("3.0.0", compatibility_baseline_for("3.0.1", tags + ["v3.0.0"], 3))
        with self.assertRaises(SystemExit):
            compatibility_baseline_for("2.0.0", tags + ["v3.0.0"], 3)

class ReleaseBaselineTests(unittest.TestCase):
    def test_source_fallback_requires_exact_approved_commit(self):
        policy = {"sourceOnlyBaselines": {"3.0.0": "abc"}}
        self.assertEqual("abc", source_baseline_commit("3.0.0", policy, "abc"))
        for version, commit in (("3.0.1", "abc"), ("3.0.0", "changed")):
            with self.assertRaises(SystemExit):
                source_baseline_commit(version, policy, commit)

    def test_baseline_identity_and_version(self):
        import tempfile
        with tempfile.TemporaryDirectory() as directory:
            package = Path(directory) / "StructuralInspection.3.0.0.nupkg"
            with self.assertRaises(SystemExit):
                verify_baseline_package(package, "3.0.0")
            for id, version in (("StructuralInspection", "3.0.0"),
                                ("Other", "3.0.0"), ("StructuralInspection", "3.0.1")):
                with zipfile.ZipFile(package, "w") as archive:
                    archive.writestr("StructuralInspection.nuspec",
                        f"<package><metadata><id>{id}</id><version>{version}</version></metadata></package>")
                if (id, version) == ("StructuralInspection", "3.0.0"):
                    self.assertEqual(package, verify_baseline_package(package, "3.0.0"))
                else:
                    with self.assertRaises(SystemExit):
                        verify_baseline_package(package, "3.0.0")

class SkillTests(unittest.TestCase):
    def test_packaged_skill_must_match_source_and_have_no_hooks(self):
        root = Path(__file__).resolve().parents[1]
        files = sorted(SKILL_FILES)
        for mode in ("valid", "missing", "changed", "extra", "hook"):
            with zipfile.ZipFile(io.BytesIO(), "w") as archive:
                for name in files:
                    if mode == "missing" and name.endswith("entrypoints.md"):
                        continue
                    archive.writestr(name, b"wrong" if mode == "changed" else (root/name).read_bytes())
                if mode == "extra":
                    archive.writestr("skills/structuralinspection/references/unexpected.md", "unexpected")
                if mode == "hook":
                    archive.writestr("buildTransitive/Unexpected.targets", "<Project/>")
                if mode == "valid":
                    validate_skill(archive)
                else:
                    with self.assertRaises(SystemExit):
                        validate_skill(archive)

class SkillEvaluationMaterialTests(unittest.TestCase):
    def test_extracts_only_task_relevant_packaged_references(self):
        import hashlib
        import json
        import subprocess
        import sys
        import tempfile

        root = Path(__file__).resolve().parents[1]
        common = {"entrypoints.md", "source-generator.md", "inspection.md",
                  "results.md", "projection.md", "presentation.md"}
        with tempfile.TemporaryDirectory() as directory:
            work = Path(directory)
            package = work / "sample.nupkg"
            with zipfile.ZipFile(package, "w") as archive:
                for name in sorted(SKILL_FILES):
                    archive.write(root / name, name)
            for task in ("basic", "advanced"):
                output = work / task
                run = subprocess.run(
                    [sys.executable, str(root / "eng/skill-evaluation/prepare.py"),
                     str(package), str(output), "1", "--task", task],
                    check=True, capture_output=True, text=True)
                self.assertEqual(len(json.loads(run.stdout)["include"]), 2)
                expected = common | ({"localization.md"} if task == "advanced" else set())
                self.assertEqual({p.name for p in (output / "references").iterdir()}, expected)
                metadata = json.loads((output / "metadata.json").read_text(encoding="utf-8"))
                self.assertEqual(metadata["task"], task)
                self.assertEqual(set(metadata["documents"]), {"SKILL.md", "task.txt"} |
                                 {"references/" + name for name in expected})
                for name, digest in metadata["documents"].items():
                    self.assertEqual(hashlib.sha256((output / name).read_bytes()).hexdigest(), digest)

if __name__ == "__main__":
    unittest.main()
