"""Verify Earthlike setup SQL against installed, unmodified native frontend schemas."""
import importlib.util
import os
from pathlib import Path
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("earthlike_native_loader", ROOT / "tools" / "progression-native.py")
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)
MAP = "{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js"
YNAMP = Path(os.environ.get("LOCALAPPDATA", "")) / "Firaxis Games" / "Sid Meier's Civilization VII" / "Mods" / "ynamp" / "modules"


@unittest.skipUnless(native.DEFAULT_BASE.exists(), "Requires installed native frontend schemas")
class EarthlikeSetup(unittest.TestCase):
    def check_map_choices(self, ynamp):
        db = native.frontend_database()
        self.addCleanup(db.close)
        db.executescript((native.DEFAULT_BASE / "Assets" / "schema" / "frontend" /
                         "schema-frontend-40-misc.sql").read_text(encoding="utf-8-sig"))
        native.load_xml(db, native.DEFAULT_BASE / "modules" / "core" / "config" / "SetupParameters.xml")
        if ynamp:
            native.load_xml(db, YNAMP / "config" / "config.xml")
        for name in ("OversizedMaps.sql", "SetupDefaults.sql"):
            db.executescript((ROOT / "anthroprocenia" / "config" / name).read_text())
        db.executescript((ROOT / "anthroprocenia" / "config" / "ColossalEarth.sql").read_text())
        db.executescript((ROOT / "anthroprocenia" / "config" / "Earthlike.sql").read_text())
        legacy_options = [tuple(row) for row in db.execute(
            "SELECT * FROM Parameters WHERE Key1='Map' ORDER BY Key2,ParameterID")]
        self.assertGreater(db.execute("SELECT COUNT(DISTINCT File) FROM Maps").fetchone()[0], 2)
        manifest = ET.parse(ROOT / "anthroprocenia" / "anthroprocenia.modinfo").getroot()
        ns = {"m": "ModInfo"}
        groups = manifest.findall("m:ActionGroups/m:ActionGroup", ns)
        group = next(group for group in groups if group.attrib["id"] == "map-choices")
        self.assertEqual(group.attrib["scope"], "shell")
        self.assertEqual(group.attrib["criteria"], "always")
        for name in ("colossal-earth-shell", "colossal-earth-game"):
            self.assertEqual(next(item for item in groups if item.attrib["id"] == name).attrib["criteria"], "always")
        self.assertGreater(int(group.find("m:Properties/m:LoadOrder", ns).text), max(
            int(item.find("m:Properties/m:LoadOrder", ns).text)
            for item in groups if item.attrib["id"] in ("earthlike-shell", "colossal-earth-shell", "realistic-speed")))
        sql_path = group.find("m:Actions/m:UpdateDatabase/m:Item", ns).text
        sql = (ROOT / "anthroprocenia" / sql_path).read_text()
        earth = "{anthroprocenia_map_history}maps/colossal-earth/anthro-colossal-earth-map.js"
        expected = {MAP, earth}
        labels = {}
        for name in ("Earthlike.xml", "ColossalEarth.xml"):
            for row in ET.parse(ROOT / "anthroprocenia" / "text" / "en_us" / name).getroot().find("LocalizedText"):
                labels[row.attrib["Tag"]] = row.findtext("Text")
        for _ in range(2):
            db.executescript(sql)
            choices = list(db.execute("SELECT Domain,File,Name FROM Maps"))
            self.assertEqual({row["File"] for row in choices}, expected)
            self.assertEqual({labels[row["Name"]] for row in choices}, {"Colossal Earth", "Randomized"})
            for row in db.execute("SELECT DefaultValue,Domain FROM Parameters WHERE ParameterID='Map'"):
                if any(choice["Domain"] == row["Domain"] for choice in choices):
                    self.assertIn(row["DefaultValue"], expected)
                    self.assertEqual(row["DefaultValue"], earth)
            self.assertEqual([tuple(row) for row in db.execute(
                "SELECT * FROM Parameters WHERE Key1='Map' ORDER BY Key2,ParameterID")], legacy_options,
                "old maps retain scoped metadata for saved configurations; only new-game choices are removed")

    def test_both_maps_are_selectable_and_earth_is_default_without_ynamp(self):
        self.check_map_choices(False)

    @unittest.skipUnless((YNAMP / "config" / "config.xml").exists(), "Requires installed YnAMP")
    def test_only_earth_and_randomized_are_selectable_with_valid_defaults(self):
        self.check_map_choices(True)

    def test_native_schema_options_default_size_and_isolation(self):
        db = native.frontend_database()
        self.addCleanup(db.close)
        db.executescript((native.DEFAULT_BASE / "Assets" / "schema" / "frontend" /
                         "schema-frontend-40-misc.sql").read_text(encoding="utf-8-sig"))
        native.load_xml(db, native.DEFAULT_BASE / "modules" / "core" / "config" / "SetupParameters.xml")
        db.executescript((ROOT / "anthroprocenia" / "config" / "OversizedMaps.sql").read_text())
        defaults = [tuple(row) for row in db.execute("SELECT * FROM Parameters WHERE ParameterID='Map'")]
        base_parameters = [tuple(row)[2:] for row in db.execute(
            "SELECT * FROM Parameters WHERE Key1='Map' AND Key2=?",
            ("{anthroprocenia_map_history}maps/anthro-continents-voronoi.js",))]
        sql = (ROOT / "anthroprocenia" / "config" / "Earthlike.sql").read_text()
        for _ in range(2):
            db.executescript(sql)
            self.assertEqual(len(db.execute("SELECT * FROM Maps WHERE File=?", (MAP,)).fetchall()), 1)
            row = db.execute("SELECT * FROM Maps WHERE File=?", (MAP,)).fetchone()
            self.assertEqual(row["Name"], "LOC_ANTHRO_EARTHLIKE_NAME")
            self.assertFalse(row["StaticMap"])
            self.assertEqual([tuple(row) for row in db.execute(
                "SELECT * FROM Parameters WHERE ParameterID='Map'")], defaults)
            self.assertEqual([tuple(row)[2:] for row in db.execute(
                "SELECT * FROM Parameters WHERE Key1='Map' AND Key2=? AND ParameterID NOT IN ('MapSize','CivilizationTSL')", (MAP,))], base_parameters)
            homeland = db.execute(
                "SELECT DefaultValue,ConfigurationKey FROM Parameters WHERE Key1='Map' AND Key2=? AND ParameterID='CivilizationTSL'",
                (MAP,)).fetchone()
            self.assertEqual(tuple(homeland), (1, "CivilizationTSL"))
            size = db.execute("SELECT * FROM Parameters WHERE Key1='Map' AND Key2=? AND ParameterID='MapSize'", (MAP,)).fetchone()
            self.assertEqual(size["DefaultValue"], "MAPSIZE_ANTHRO_COLOSSAL")
            self.assertFalse(size["ReadOnly"])
            self.assertFalse(size["Hidden"])
            self.assertEqual(db.execute(
                "SELECT COUNT(*) FROM ConfigurationUpdates WHERE SourceValue=? AND TargetKey='SizeType' "
                "AND TargetValue='MAPSIZE_ANTHRO_COLOSSAL'", (MAP,)).fetchone()[0], 1)
            self.assertEqual(db.execute(
                "SELECT COUNT(*) FROM ConfigurationUpdates WHERE SourceValue=? AND TargetKey='MapName'", (MAP,)).fetchone()[0], 0)
            self.assertEqual(db.execute(
                "SELECT COUNT(*) FROM SupportedValuesByMap WHERE Map=?", (MAP,)).fetchone()[0],
                db.execute("SELECT COUNT(*) FROM SupportedValuesByMap WHERE Map=?",
                           ("{anthroprocenia_map_history}maps/anthro-continents-voronoi.js",)).fetchone()[0])
        game = native.database(anthro=False, dlc=False)
        self.addCleanup(game.close)
        game.executescript((ROOT / "anthroprocenia" / "data" / "earthlike.sql").read_text())
        self.assertEqual(tuple(game.execute(
            "SELECT GridWidth,GridHeight FROM Maps WHERE MapSizeType='MAPSIZE_ANTHRO_COLOSSAL'").fetchone()), (128, 128))
        game.execute("UPDATE Maps SET DefaultPlayers=27 WHERE MapSizeType='MAPSIZE_ANTHRO_COLOSSAL'")
        game.executescript((ROOT / "anthroprocenia" / "data" / "earthlike.sql").read_text())
        self.assertEqual(game.execute(
            "SELECT DefaultPlayers FROM Maps WHERE MapSizeType='MAPSIZE_ANTHRO_COLOSSAL'").fetchone()[0], 27)

    def test_native_source_without_oversized_wrapper_is_supported(self):
        db = native.frontend_database()
        self.addCleanup(db.close)
        native.load_xml(db, native.DEFAULT_BASE / "modules" / "core" / "config" / "SetupParameters.xml")
        db.executescript((ROOT / "anthroprocenia" / "config" / "Earthlike.sql").read_text())
        self.assertIsNotNone(db.execute("SELECT * FROM Maps WHERE File=?", (MAP,)).fetchone())
        self.assertEqual(db.execute(
            "SELECT DefaultValue FROM Parameters WHERE Key1='Map' AND Key2=? AND ParameterID='MapSeaLevel'", (MAP,)
        ).fetchone()[0], "SEA_LEVEL_STANDARD")
        self.assertEqual(db.execute(
            "SELECT COUNT(*) FROM MapSizes WHERE MapSizeType='MAPSIZE_ANTHRO_COLOSSAL'").fetchone()[0],
            db.execute("SELECT COUNT(*) FROM MapSizes WHERE MapSizeType='MAPSIZE_HUGE'").fetchone()[0])

    @unittest.skipUnless((YNAMP / "config" / "config.xml").exists(), "Requires installed YnAMP")
    def test_ynamp_start_options_and_colossal_player_limits_survive(self):
        db = native.frontend_database()
        self.addCleanup(db.close)
        db.executescript((native.DEFAULT_BASE / "Assets" / "schema" / "frontend" /
                         "schema-frontend-40-misc.sql").read_text(encoding="utf-8-sig"))
        native.load_xml(db, native.DEFAULT_BASE / "modules" / "core" / "config" / "SetupParameters.xml")
        native.load_xml(db, YNAMP / "config" / "config.xml")
        db.executescript((ROOT / "anthroprocenia" / "config" / "OversizedMaps.sql").read_text())
        sizes = [tuple(row) for row in db.execute(
            "SELECT * FROM MapSizes WHERE MapSizeType='MAPSIZE_ANTHRO_COLOSSAL' ORDER BY Domain")]
        self.assertTrue(sizes)
        db.executescript((ROOT / "anthroprocenia" / "config" / "Earthlike.sql").read_text())
        self.assertEqual([tuple(row) for row in db.execute(
            "SELECT * FROM MapSizes WHERE MapSizeType='MAPSIZE_ANTHRO_COLOSSAL' ORDER BY Domain")], sizes)
        options = {row[0] for row in db.execute("SELECT Value FROM SupportedValuesByMap WHERE Map=?", (MAP,))}
        self.assertIn("START_POSITION_REGION", options)
        self.assertIn("START_POSITION_RELATIVE_DISTANCE", options)
        self.assertNotIn("START_POSITION_TRUE", options)


if __name__ == "__main__":
    unittest.main()
