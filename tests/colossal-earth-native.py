"""Colossal Earth must register and populate entirely without a map-provider mod."""
from pathlib import Path
import importlib.util
import json
import math
import re
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("progression_native", ROOT / "tools" / "progression-native.py")
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)
MOD = ROOT / "anthroprocenia"
SCRIPT = "{anthroprocenia_map_history}maps/colossal-earth/anthro-colossal-earth-map.js"


class ColossalEarthNative(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.front = native.frontend_database()
        cls.front.executescript((native.DEFAULT_BASE / "Assets" / "schema" / "frontend" /
                                 "schema-frontend-40-misc.sql").read_text(encoding="utf-8-sig"))
        native.load_xml(cls.front, native.DEFAULT_BASE / "modules" / "core" / "config" / "SetupParameters.xml")
        for name in ("OversizedMaps.sql", "SetupDefaults.sql", "ColossalEarth.sql", "ColossalEarth.sql"):
            cls.front.executescript((MOD / "config" / name).read_text(encoding="utf-8"))
        cls.game = native.database()
        for relative in ("data/colossal-earth.sql",
                         "maps/colossal-earth/anthro-colossal-earth-coordinates.sql",
                         "maps/colossal-earth/anthro-colossal-earth-regions.sql",
                         "data/colossal-earth-wonders.sql"):
            cls.game.executescript((MOD / relative).read_text(encoding="utf-8"))

    @classmethod
    def tearDownClass(cls):
        cls.front.close()
        cls.game.close()

    def test_native_registration_has_fixed_size_and_own_localized_controls(self):
        self.assertTrue(self.front.execute("SELECT StaticMap FROM Maps WHERE File=?", (SCRIPT,)).fetchone()[0])
        options = {row["ParameterID"]: row for row in self.front.execute(
            "SELECT * FROM Parameters WHERE Key1='Map' AND Key2=?", (SCRIPT,))}
        self.assertEqual(options["MapSize"]["DefaultValue"], "MAPSIZE_ANTHRO_COLOSSAL")
        self.assertTrue(options["MapSize"]["ReadOnly"])
        self.assertEqual(str(options["CivilizationTSL"]["DefaultValue"]), "1")
        self.assertEqual(options["NWPlacementMode"]["DefaultValue"], "real-only")
        self.assertFalse(any("YNAMP" in row["Name"] for row in options.values()))
        self.assertTrue(self.front.execute(
            "SELECT 1 FROM ConfigurationUpdates WHERE SourceValue=? AND TargetKey='MapName' "
            "AND TargetValue='AnthroColossalEarth'", (SCRIPT,)).fetchone())
        for row in self.front.execute("SELECT MaxPlayers,DefaultPlayers FROM MapSizes WHERE MapSizeType='MAPSIZE_ANTHRO_COLOSSAL'"):
            self.assertEqual(tuple(row), (63, 63))
        self.assertEqual(tuple(self.game.execute(
            "SELECT GridWidth,GridHeight,DefaultPlayers FROM Maps WHERE MapSizeType='MAPSIZE_ANTHRO_COLOSSAL'").fetchone()),
            (128, 128, 63))

    def test_all_native_and_added_civilizations_have_bundled_homelands(self):
        active = {row[0] for row in self.game.execute(
            "SELECT CivilizationType FROM Civilizations WHERE StartingCivilizationLevelType='CIVILIZATION_LEVEL_FULL_CIV'")}
        starts = {row[0] for row in self.game.execute("SELECT Civilization FROM AnthroColossalEarthStarts")}
        self.assertFalse(active - starts, f"Missing true starts: {sorted(active - starts)}")
        self.assertFalse(self.game.execute(
            "SELECT 1 FROM AnthroColossalEarthStarts WHERE X<0 OR X>=128 OR Y<0 OR Y>=128").fetchone())
        self.assertEqual(self.game.execute("SELECT COUNT(*) FROM AnthroColossalEarthCoordinates").fetchone()[0], 180 * 94)

    def test_projected_resource_regions_and_wonders_are_self_contained(self):
        self.assertEqual(self.game.execute("SELECT COUNT(*) FROM AnthroEarthRegions").fetchone()[0], 60)
        self.assertFalse(self.game.execute(
            "SELECT 1 FROM AnthroEarthRegions WHERE Width<=0 OR Height<=0 OR X+Width>128 OR Y+Height>128").fetchone())
        self.assertEqual(self.game.execute("SELECT COUNT(*) FROM AnthroColossalEarthWonders").fetchone()[0], 19)
        self.assertFalse(self.game.execute(
            "SELECT 1 FROM sqlite_master WHERE name IN ('StartPosition','NaturalWonderPosition','RegionPosition')").fetchone())

    def test_wonder_anchors_remain_within_one_geographic_tile(self):
        data = (MOD / "maps" / "colossal-earth" / "anthro-colossal-earth-data.js").read_text(encoding="utf-8")
        translation = json.loads(re.search(r"export const africaTranslation = ([^\n]+);", data).group(1))
        african_sources = set(translation["sourcePlots"])
        for kind, x, y, longitude, latitude in self.game.execute("SELECT * FROM AnthroColossalEarthWonders"):
            source_y = min(127, max(0, math.floor((math.sin(math.radians(latitude)) + 1) * 64)))
            source_x = math.floor((longitude + 180) * 128 / 360 - (source_y & 1) / 2) % 128
            shifted = source_y * 128 + source_x in african_sources
            if kind in ("FEATURE_HOERIKWAGGO", "FEATURE_KILIMANJARO"):
                self.assertTrue(shifted, f"{kind} must move with Africa")
            if shifted:
                x = (x - translation["columns"]) % 128
            actual_lon = ((x + 0.5 + (y & 1) / 2) * 360 / 128) % 360 - 180
            actual_lat = math.degrees(math.asin(2 * (y + 0.5) / 128 - 1))
            dlat, dlon = math.radians(actual_lat - latitude), math.radians(actual_lon - longitude)
            h = math.sin(dlat / 2) ** 2 + math.cos(math.radians(actual_lat)) * math.cos(math.radians(latitude)) * math.sin(dlon / 2) ** 2
            self.assertLess(2 * 6371.0088 * math.asin(math.sqrt(min(1, h))), 230, kind)

    def test_every_registered_file_exists_without_provider_imports(self):
        manifest = ET.parse(MOD / "anthroprocenia.modinfo").getroot()
        ns = {"m": "ModInfo"}
        items = [item.text for item in manifest.findall(".//m:Item", ns)]
        for name in items:
            self.assertTrue((MOD / name).is_file(), name)
        for path in (MOD / "maps" / "colossal-earth").glob("*.js"):
            self.assertNotIn("from '/ged-ynamp/", path.read_text(encoding="utf-8"), str(path))
        self.assertNotIn("patch-ynamp-earth", (ROOT / "install-publish.ps1").read_text())


if __name__ == "__main__":
    unittest.main()
