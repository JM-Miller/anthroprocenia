"""Verify naval transport SQL against installed native schemas, all Ages and DLC."""
import importlib
import re
from pathlib import Path
import sys
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
native = importlib.import_module("progression-native")
SQL = (native.MOD / "data" / "naval-transport.sql").read_text(encoding="utf-8")
NS = {"m": "ModInfo", "e": "GameEffects"}
GROUPS = ET.parse(native.MOD / "anthroprocenia.modinfo").getroot().findall(
    "m:ActionGroups/m:ActionGroup", NS)
PATCH = next(g for g in GROUPS if g.get("id") == "naval-transport")
EFFECTS = ET.parse(native.MOD / "data" / "naval-transport-gameeffects.xml").getroot()
TAG = "UNIT_CLASS_ANTHRO_NAVAL_TRANSPORT"
ABILITY = "ABILITY_ANTHRO_NAVAL_TRANSPORT"
COMMAND_TAGS = {TAG, "UNIT_CLASS_COMMAND", "UNIT_COMMAND_RADIUS", "UNIT_CLASS_FLEET_COMMANDER"}


def order(group):
    return int(group.findtext("m:Properties/m:LoadOrder", default="0", namespaces=NS))


def prepare(db, age):
    for group in sorted(GROUPS, key=order):
        if (group.get("scope") != "game" or group.get("criteria") not in ("always", age)
                or order(group) >= order(PATCH)):
            continue
        for item in group.findall("m:Actions/m:UpdateDatabase/m:Item", NS):
            path = native.MOD / item.text
            if path.suffix == ".sql":
                db.executescript(path.read_text(encoding="utf-8"))
            else:
                native.load_xml(db, path)


def rows(db, table):
    return set(map(tuple, db.execute(f'SELECT * FROM "{table}"')))


def units(db):
    return {r["UnitType"]: dict(r) for r in db.execute("SELECT * FROM Units")}


class NavalTransportNative(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.samples = {}
        for age in native.AGES:
            db = native.database(age=age, anthro=False)
            prepare(db, age)
            before = units(db)
            routes = {r[0] for r in db.execute(
                "SELECT Type FROM TypeTags WHERE Tag IN "
                "('UNIT_CLASS_TRADE_ROUTE','UNIT_CLASS_SEA_TRADE_ROUTE')")}
            eligible = {u for u, r in before.items() if r["Domain"] == "DOMAIN_SEA"
                        and (r["CanTrain"] or (r["CanPurchase"] and r["MustPurchase"]) or u not in routes)}
            tables = [r[0] for r in db.execute(
                "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'")]
            snapshot = {t: rows(db, t) for t in tables}
            db.executescript(SQL)
            cls.samples[age] = db, before, eligible, snapshot
            cls.addClassCleanup(db.close)

    def test_roster_includes_native_dlc_custom_and_generated_ships_but_not_automated_trade(self):
        representatives = {
            "antiquity": {"UNIT_GALLEY", "UNIT_QUADRIREME", "UNIT_DHOW", "UNIT_ANTHRO_JAVANESE_1",
                          "UNIT_ANTHRO_WAR_CANOES"},
            "exploration": {"UNIT_COG", "UNIT_CARRACK", "UNIT_CORSAIR", "UNIT_ANTHRO_VENICE_1"},
            "modern": {"UNIT_IRONCLAD", "UNIT_BATTLESHIP", "UNIT_SUBMARINE", "UNIT_MIKASA"},
        }
        for age, (db, before, eligible, _) in self.samples.items():
            with self.subTest(age=age):
                actual = {r[0] for r in db.execute("SELECT Type FROM TypeTags WHERE Tag=?", (TAG,))}
                self.assertEqual(actual, eligible)
                self.assertTrue(representatives[age] <= actual)
                self.assertIn("UNIT_TREASURE_FLEET_SMALL", actual)
                self.assertNotIn("UNIT_TRADE_SHIP", actual)
                if "UNIT_TANKWA" in before:
                    self.assertNotIn("UNIT_TANKWA", actual)
                for unit in eligible:
                    self.assertTrue(COMMAND_TAGS <= {r[0] for r in db.execute(
                        "SELECT Tag FROM TypeTags WHERE Type=?", (unit,))}, unit)

    def test_only_commander_fields_change_and_existing_specializations_and_combat_costs_survive(self):
        for age, (db, before, eligible, snapshot) in self.samples.items():
            with self.subTest(age=age):
                expected = {u: {**r, **({
                    "FormationClass": "FORMATION_CLASS_COMMAND", "CanEarnExperience": 1,
                    "PromotionClass": r["PromotionClass"] or "PROMOTION_CLASS_ANTHRO_NAVAL_TRANSPORT",
                } if u in eligible else {})} for u, r in before.items()}
                self.assertEqual(units(db), expected)
                self.assertEqual(units(db)["UNIT_CARRIER_COMMANDER"]["PromotionClass"],
                                 "PROMOTION_CLASS_CARRIER_COMMANDER")
                changed = {"Units", "Types", "Tags", "TypeTags", "UnitAbilities",
                           "UnitClass_Abilities", "UnitAbilityModifiers", "EmbarkationValidTerrains"}
                for table in snapshot.keys() - changed:
                    self.assertEqual(rows(db, table), snapshot[table], table)
                for table in changed - {"Units", "EmbarkationValidTerrains"}:
                    self.assertTrue(snapshot[table] <= rows(db, table), table)

    def test_war_canoes_are_unlocked_naval_units_that_upgrade_to_galley(self):
        db, before, eligible, _ = self.samples["antiquity"]
        unit = "UNIT_ANTHRO_WAR_CANOES"
        row = before[unit]
        self.assertIn(unit, eligible)
        self.assertTrue(row["CanTrain"] and row["CanPurchase"])
        self.assertEqual((row["Domain"], row["CoreClass"], row["Tier"], row["BaseMoves"]),
                         ("DOMAIN_SEA", "CORE_CLASS_MILITARY", 1, 2))
        self.assertIsNone(row["TraitType"])
        self.assertIsNone(row["StrategicResource"])
        self.assertFalse(db.execute("SELECT 1 FROM ProgressionTreeNodeUnlocks WHERE TargetType=?",
                                    (unit,)).fetchall())
        self.assertEqual(db.execute("SELECT UpgradeUnit FROM UnitUpgrades WHERE Unit=?",
                                    (unit,)).fetchone()[0], "UNIT_GALLEY")
        costs = {r[0]: r[1] for r in db.execute(
            "SELECT UnitType, Cost FROM Unit_Costs WHERE YieldType='YIELD_PRODUCTION' "
            "AND UnitType IN (?, 'UNIT_GALLEY')", (unit,))}
        self.assertLessEqual(costs[unit], costs["UNIT_GALLEY"])

    def test_active_class_ability_grants_native_land_packing_without_changing_capacities(self):
        self.assertEqual(EFFECTS.tag, "{GameEffects}GameEffects")
        self.assertEqual(len(EFFECTS), 1)
        modifier = EFFECTS.find("e:Modifier", NS)
        self.assertEqual((modifier.get("collection"), modifier.get("effect")),
                         ("COLLECTION_OWNER", "EFFECT_UNIT_ADJUST_ABILITY"))
        self.assertEqual([(a.get("name"), a.text) for a in modifier],
                         [("AbilityType", "ABILITY_FLEET_PACK_LAND_UNITS")])
        for age, (db, _, eligible, _) in self.samples.items():
            with self.subTest(age=age):
                granted = {r[0] for r in db.execute(
                    "SELECT tt.Type FROM TypeTags tt "
                    "JOIN Tags t ON t.Tag=tt.Tag AND t.Category='UNIT_CLASS' "
                    "JOIN UnitClass_Abilities ca ON ca.UnitClassType=tt.Tag "
                    "JOIN UnitAbilities a ON a.UnitAbilityType=ca.UnitAbilityType AND a.Inactive=0 "
                    "JOIN Types ty ON ty.Type=a.UnitAbilityType AND ty.Kind='KIND_ABILITY' "
                    "JOIN UnitAbilityModifiers am ON am.UnitAbilityType=a.UnitAbilityType "
                    "WHERE tt.Tag=? AND a.UnitAbilityType=? AND am.ModifierId=?",
                    (TAG, ABILITY, modifier.get("id")))}
                self.assertEqual(granted, eligible)
                self.assertEqual(db.execute("SELECT Inactive FROM UnitAbilities WHERE UnitAbilityType="
                                            "'ABILITY_FLEET_PACK_LAND_UNITS'").fetchone()[0], 1)

    def test_embarkation_whitelist_removal_includes_navigable_rivers_and_is_idempotent(self):
        for age, (db, _, _, snapshot) in self.samples.items():
            with self.subTest(age=age):
                self.assertIn(("UNIT_EMBARKATION_INLAND_WATER", "TERRAIN_NAVIGABLE_RIVER"),
                              snapshot["EmbarkationValidTerrains"])
                self.assertFalse(rows(db, "EmbarkationValidTerrains"))
                first = {t: rows(db, t) for t in snapshot}
                db.executescript(SQL)
                self.assertEqual({t: rows(db, t) for t in snapshot}, first)
                self.assertFalse(db.execute("SELECT name FROM sqlite_temp_master").fetchall())

    def test_always_game_registration_follows_other_unit_database_sources(self):
        self.assertEqual((PATCH.get("scope"), PATCH.get("criteria")), ("game", "always"))
        self.assertEqual([i.text for i in PATCH.findall("m:Actions/m:UpdateDatabase/m:Item", NS)],
                         ["data/naval-transport.sql", "data/naval-transport-gameeffects.xml"])
        for group in GROUPS:
            if group is not PATCH and group.get("scope") == "game" and group.find("m:Actions/m:UpdateDatabase", NS) is not None:
                sources = [native.MOD / item.text for item in group.findall("m:Actions/m:UpdateDatabase/m:Item", NS)]
                if any(re.search(r"\b(?:Units|TypeTags|UnitClass_Abilities|Unit_Abilities)\b",
                                 path.read_text(encoding="utf-8")) for path in sources):
                    self.assertGreater(order(PATCH), order(group), group.get("id"))


if __name__ == "__main__":
    unittest.main()
