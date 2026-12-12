import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class PublicApiUseCases(unittest.TestCase):
    def test_each_public_type_has_a_documented_use_case(self):
        inventory = (ROOT / "docs/v3-public-api-candidate.txt").read_text(encoding="utf-8")
        guide = (ROOT / "docs/public-api-use-cases.md").read_text(encoding="utf-8")
        types = []
        for entry in inventory.splitlines():
            if entry.startswith("type "):
                name = entry.split()[1].removeprefix("StructuralInspection.")
                types.append(re.sub(r"`\d+|<[^>]*>", "", name).replace("+", "."))
        self.assertTrue(types)
        documented = []
        for row in guide.splitlines():
            if not row.startswith("| "):
                continue
            scenario, names, evidence = (column.strip() for column in row.strip("|").split("|"))
            if names == "公開型":
                continue
            with self.subTest(scenario=scenario):
                self.assertTrue(scenario)
                matches = re.findall(r"`([\w.]+)`", names)
                self.assertTrue(matches, names)
                documented.extend(matches)
                links = re.findall(r"\]\(([^)#]+)", evidence)
                self.assertTrue(links, evidence)
                for link in links:
                    self.assertTrue((ROOT / "docs" / link).exists(), link)
        self.assertCountEqual(types, documented)
