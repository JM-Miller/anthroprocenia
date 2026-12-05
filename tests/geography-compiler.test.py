"""Validate authored geography before it reaches either renderer."""
import importlib.util
from pathlib import Path
import tempfile
import unittest

SPEC = importlib.util.spec_from_file_location(
    "build_geography", Path(__file__).resolve().parents[1] / "tools" / "build-geography.py")
compiler = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(compiler)

BASE = """<Geography width="2" height="2">
<Area id="world" kind="world" name="World"/>
<Area id="continent" kind="continent" name="Continent" parent="world"/>
<Area id="subcontinent" kind="subcontinent" name="Subcontinent" parent="continent"/>
<Area id="region" kind="region" name="Region" parent="subcontinent"/>
<Area id="subregion" kind="subregion" name="Subregion" parent="region" tiles="0-3"/>
{extra}
</Geography>"""


class GeographyCompiler(unittest.TestCase):
    def compile(self, xml):
        with tempfile.TemporaryDirectory() as directory:
            source = Path(directory) / "geography.xml"
            source.write_text(xml, encoding="utf-8")
            return compiler.compile_geography(source)

    def test_exact_coverage_rejects_gaps_overlaps_and_invalid_ranges(self):
        self.compile(BASE.format(extra=""))
        for tiles, message in [("0-2", "cover 3 of 4"), ("0-3,3", "Overlapping"),
                               ("0-4", "Invalid tile range"), ("3-0", "Invalid tile range")]:
            with self.subTest(tiles=tiles), self.assertRaisesRegex(ValueError, message):
                self.compile(BASE.format(extra="").replace('tiles="0-3"', f'tiles="{tiles}"'))
        with self.assertRaisesRegex(ValueError, "Overlapping"):
            self.compile(BASE.format(extra=(
                '<Area id="other" kind="subregion" name="Other" parent="region" tiles="3"/>')))

    def test_incorrect_ancestry_and_feature_cycles_are_rejected(self):
        with self.assertRaisesRegex(ValueError, "Invalid region parent"):
            self.compile(BASE.format(extra="").replace('parent="subcontinent"', 'parent="world"'))
        with self.assertRaisesRegex(ValueError, "Cycle"):
            self.compile(BASE.format(extra=(
                '<Area id="a" kind="river" name="A" parent="b" tiles="0"/>'
                '<Area id="b" kind="mountains" name="B" parent="a" tiles="1"/>')))

    def test_identity_rules_require_existing_correctly_typed_areas(self):
        rule = ('<CountryIdentity id="historical" civilizations="EXAMPLE" island="region"'
                ' name="Historical" adjective="Historic" people="People"/>')
        with self.assertRaisesRegex(ValueError, "Missing island"):
            self.compile(BASE.format(extra=rule))
        with self.assertRaisesRegex(ValueError, "Invalid majorityLand"):
            self.compile(BASE.format(extra=rule.replace('island="region"', 'island="region" majorityLand="yes"')))


if __name__ == "__main__":
    unittest.main()
