import tempfile
import unittest
from pathlib import Path
from zipfile import ZipFile

import validate
from skill_trial import stage


class SkillTrialTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.path = Path(temp.name)
        self.package = self.path / "test.nupkg"
        self.target = self.path / "reader"
        self.sha = "a" * 40

    def pack(self, version, broken=False):
        with ZipFile(self.package, "w") as archive:
            archive.writestr("StructuralInspection.nuspec",
                f'<package xmlns="urn:test"><metadata><id>StructuralInspection</id><version>{version}</version>'
                f'<repository commit="{self.sha}"/></metadata></package>')
            for name in validate.SKILL_FILES:
                data = (validate.ROOT / name).read_bytes()
                archive.writestr(name, data + b"!" if broken and name.endswith("SKILL.md") else data)
            archive.writestr("README.md", "No hints from the repository")

    def test_only_task_and_packaged_skill_are_visible(self):
        self.pack(validate.version())
        stage(self.package, self.target, self.sha)
        files = {p.relative_to(self.target).as_posix() for p in self.target.rglob("*") if p.is_file()}
        self.assertEqual(files, validate.SKILL_FILES | {"task.txt"})
        with self.assertRaises(FileExistsError):
            stage(self.package, self.target, self.sha)

    def test_reject_stale_or_modified_material_before_staging(self):
        for version, commit, broken in [(validate.version(), "b"*40, False),
                                        ("0.0.1", self.sha, False), (validate.version(), self.sha, True)]:
            self.pack(version, broken)
            with self.assertRaises(SystemExit):
                stage(self.package, self.target, commit)
            self.assertFalse(self.target.exists())
