import json
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

from set_version import set_version
import validate


class VersionEditTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        root = Path(temp.name)
        for change in (patch.object(validate, "ROOT", root), patch.object(validate, "baseline", return_value=None)):
            change.start()
            self.addCleanup(change.stop)
        (root / "eng").mkdir()
        (root / "eng/release-policy.json").write_text('{"approvedStableMajor":3}')
        self.props = root / "Directory.Build.props"
        self.props.write_bytes(b"<Project><PropertyGroup><Version>4.0.0-rc.1</Version></PropertyGroup></Project>")
        self.log = root / "CHANGELOG.md"
        self.log.write_bytes("## 未リリース\r\n\r\n- 修正\r\n\r\n## 4.0.0-rc.1\r\n".encode())

    def test_advances_once_without_rewriting_history(self):
        set_version("4.0.0-rc.2")
        set_version("4.0.0-rc.2")
        self.assertEqual("4.0.0-rc.2", validate.version())
        self.assertEqual(self.log.read_bytes(),
                         "## 未リリース\r\n\r\n## 4.0.0-rc.2\r\n\r\n- 修正\r\n\r\n## 4.0.0-rc.1\r\n".encode())

    def test_rejects_invalid_regressing_or_unapproved_stable_version_before_edits(self):
        original = self.props.read_bytes(), self.log.read_bytes()
        for target in ("4.0.0-rc.02", "4.0.0-alpha.1", "4.0.0", "4.1.65535-rc.1"):
            with self.subTest(target=target), self.assertRaises(SystemExit):
                set_version(target)
            self.assertEqual(original, (self.props.read_bytes(), self.log.read_bytes()))

    def test_only_the_unreleased_heading_is_updated(self):
        intro = "説明中の `## 未リリース` は維持\n".encode()
        self.log.write_bytes(intro + self.log.read_bytes().replace(b"\r\n", b"\n"))
        set_version("4.0.0-rc.3")
        self.assertTrue(self.log.read_bytes().startswith(intro + "## 未リリース\n\n## 4.0.0-rc.3\n".encode()))

    def test_missing_heading_leaves_both_files_unchanged(self):
        self.log.write_bytes(b"## 4.0.0-rc.1\n")
        with self.assertRaises(SystemExit):
            set_version("4.0.0-rc.2")
        self.assertEqual("4.0.0-rc.1", validate.version())
        self.assertEqual(b"## 4.0.0-rc.1\n", self.log.read_bytes())


class AssemblyVersionTests(unittest.TestCase):
    def test_evaluated_project_versions(self):
        project = validate.ROOT / "src/StructuralInspection/StructuralInspection.csproj"
        for version, assembly, file in (
            ("4.2.13-rc.7", "4.0.0.0", "4.2.13.0"),
            ("4.2.13", "4.0.0.0", "4.2.13.0"),
            ("12.34.56-alpha.1", "12.0.0.0", "12.34.56.0"),
        ):
            with self.subTest(version=version):
                output = subprocess.check_output([
                    "dotnet", "msbuild", str(project), "-nologo", f"-p:Version={version}",
                    "-getProperty:PackageVersion,AssemblyVersion,FileVersion"
                ], env={**os.environ, "DOTNET_NOLOGO": "1"})
                self.assertEqual(json.loads(output)["Properties"], {
                    "PackageVersion": version, "AssemblyVersion": assembly, "FileVersion": file,
                })
