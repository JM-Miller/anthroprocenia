"""Verify low AI city-project preferences against every native Age schema."""
import importlib
from pathlib import Path
import sys
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
native = importlib.import_module("progression-native")
SQL = (native.MOD / "data" / "ai-city-projects.sql").read_text(encoding="utf-8")


class CityProjectPriority(unittest.TestCase):
    def test_city_projects_are_deprioritized_without_changing_town_projects_or_build_options(self):
        for age in native.AGES:
            with self.subTest(age=age), native.database(age=age, anthro=False) as db:
                db.executescript((native.MOD / "data" / "city-development-projects.sql").read_text(encoding="utf-8"))
                projects = [tuple(row) for row in db.execute("SELECT * FROM Projects ORDER BY ProjectType")]
                city = {row[0] for row in db.execute(
                    "SELECT ProjectType FROM Projects WHERE TownOnly=0 AND TownDefault=0 AND ExclusiveSpecialization=0")}
                self.assertTrue(city)
                self.assertTrue({f"PROJECT_ANTHRO_DEVELOP_{yield_type}" for yield_type in
                                 ("FOOD", "PRODUCTION", "GOLD", "SCIENCE", "CULTURE", "HAPPINESS")} <= city)
                excluded = [tuple(row) for row in db.execute(
                    "SELECT f.* FROM AiFavoredItems f JOIN AiLists l USING(ListType) "
                    "WHERE l.System<>'ProjectBiases' OR f.Item NOT IN "
                    "(SELECT ProjectType FROM Projects WHERE TownOnly=0 AND TownDefault=0 AND ExclusiveSpecialization=0) "
                    "ORDER BY f.ListType,f.Item,f.Value,f.Favored,f.StringVal")]
                db.executescript(SQL)
                self.assertEqual({tuple(row) for row in db.execute(
                    "SELECT Item,Value,Favored FROM AiFavoredItems WHERE ListType='Anthro City Project Production'")},
                    {(project, -95, 0) for project in city})
                self.assertEqual(tuple(db.execute(
                    "SELECT LeaderType,System FROM AiLists WHERE ListType='Anthro City Project Production'").fetchone()),
                    ("TRAIT_LEADER_MAJOR_CIV", "ProjectBiases"))
                self.assertEqual(db.execute(
                    "SELECT COUNT(*) FROM AiFavoredItems f JOIN AiLists l USING(ListType) "
                    "WHERE l.System='ProjectBiases' AND f.Value>0 AND f.Item IN "
                    "(SELECT ProjectType FROM Projects WHERE TownOnly=0 AND TownDefault=0 AND ExclusiveSpecialization=0)"
                ).fetchone()[0], 0)
                self.assertEqual(projects, [tuple(row) for row in db.execute("SELECT * FROM Projects ORDER BY ProjectType")])
                self.assertEqual(excluded, [tuple(row) for row in db.execute(
                    "SELECT f.* FROM AiFavoredItems f JOIN AiLists l USING(ListType) "
                    "WHERE l.System<>'ProjectBiases' OR f.Item NOT IN "
                    "(SELECT ProjectType FROM Projects WHERE TownOnly=0 AND TownDefault=0 AND ExclusiveSpecialization=0) "
                    "ORDER BY f.ListType,f.Item,f.Value,f.Favored,f.StringVal")])
                before = [tuple(row) for row in db.execute(
                    "SELECT * FROM AiFavoredItems ORDER BY ListType,Item,Value,Favored,StringVal")]
                db.executescript(SQL)
                self.assertEqual(before, [tuple(row) for row in db.execute(
                    "SELECT * FROM AiFavoredItems ORDER BY ListType,Item,Value,Favored,StringVal")])

    def test_bias_loads_after_city_projects_and_generated_content(self):
        manifest = ET.parse(native.MOD / "anthroprocenia.modinfo").getroot()
        ns = {"m": "ModInfo"}
        orders = {group.attrib["id"]: int(group.find("m:Properties/m:LoadOrder", ns).text)
                  for group in manifest.findall("m:ActionGroups/m:ActionGroup", ns)
                  if group.find("m:Properties/m:LoadOrder", ns) is not None}
        self.assertGreater(orders["ai-city-projects"], orders["city-development-projects"])
        self.assertGreater(orders["ai-city-projects"], orders["realistic-production"])


if __name__ == "__main__":
    unittest.main()
