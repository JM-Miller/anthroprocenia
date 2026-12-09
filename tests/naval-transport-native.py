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
                           "AnthroCargoDefaults", "UnitPromotionClassSets", "UnitEmbarkationTypes",
                           "UnitClass_Abilities", "UnitAbilityModifiers", "EmbarkationValidTerrains", "GameModifiers"}
                for table in snapshot.keys() - changed:
                    self.assertEqual(rows(db, table), snapshot[table], table)
                for table in changed - {"Units", "EmbarkationValidTerrains", "AnthroCargoDefaults"}:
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

    def test_cargo_defaults_free_manifest_and_shared_promotion_progression(self):
        effects = ET.parse(native.MOD / "data" / "supply-logistics-gameeffects.xml").getroot()
        modifiers = {node.get("id"): node for node in effects}
        namespace = {"e": "GameEffects"}

        def capacity(db, unit, earned=()):
            tags = {r[0] for r in db.execute("SELECT Tag FROM TypeTags WHERE Type=?", (unit,))}
            promotions, visited, amounts = set(), set(), [4, 1]
            pending = ["MOD_ANTHRO_CARGO_PLAYERS"]

            def grant(promotion):
                if promotion not in promotions:
                    promotions.add(promotion)
                    pending.extend(r[0] for r in db.execute(
                        "SELECT ModifierId FROM UnitPromotionModifiers WHERE UnitPromotionType=?",
                        (promotion,)))

            for promotion in earned:
                grant(promotion)
            while pending:
                modifier_id = pending.pop()
                if modifier_id in visited:
                    continue
                visited.add(modifier_id)
                if modifier_id not in modifiers:
                    self.assertFalse(modifier_id.startswith("MOD_ANTHRO_CARGO"), modifier_id)
                    continue
                node = modifiers[modifier_id]
                requirements = node.findall("e:SubjectRequirements/e:Requirement", namespace)
                if any(req.findtext("e:Argument[@name='Tag']", namespaces=namespace) not in tags
                       for req in requirements):
                    continue
                args = {a.get("name"): a.text for a in node.findall("e:Argument", namespace)}
                if node.get("effect") == "EFFECT_ATTACH_MODIFIERS":
                    pending.extend(item.strip() for item in args["ModifierId"].split(","))
                elif node.get("effect") == "EFFECT_GRANT_UNIT_PROMOTION":
                    grant(args["UnitPromotionType"])
                elif node.get("effect") == "EFFECT_ARMY_ADJUST_UNIT_CAPACITY":
                    amounts[0 if args["IsCombat"] == "true" else 1] += int(args["Amount"])
            return tuple(amounts), promotions

        named = {"UNIT_ANTHRO_WAR_CANOES": 1, "UNIT_GALLEY": 2, "UNIT_QUADRIREME": 2,
                 "UNIT_COG": 3, "UNIT_CARRACK": 3, "UNIT_GALLEON": 4,
                 "UNIT_SHIP_OF_THE_LINE": 4, "UNIT_SHIP_OF_LINE": 4,
                 "UNIT_DREADNOUGHT": 5, "UNIT_DREADNAUGHT": 5, "UNIT_BATTLESHIP": 5}
        for age, (db, _, eligible, _) in self.samples.items():
            self.assertFalse(db.execute(
                "SELECT 1 FROM UnitPromotionClassSets WHERE UnitPromotionDisciplineType="
                "'DISCIPLINE_ANTHRO_CARGO_MANIFEST'").fetchall())
            for unit in eligible | {"UNIT_ANTHRO_SUPPLY_LINE"}:
                with self.subTest(age=age, unit=unit):
                    baseline = db.execute("SELECT Capacity FROM AnthroCargoDefaults WHERE UnitType=?",
                                          (unit,)).fetchone()[0]
                    if unit in named:
                        self.assertEqual(baseline, named[unit])
                    self.assertEqual(capacity(db, unit)[0], (baseline, baseline))
                    self.assertIn("PROMOTION_ANTHRO_CARGO_MANIFEST", capacity(db, unit)[1])
                    promotion_class = db.execute("SELECT PromotionClass FROM Units WHERE UnitType=?",
                                                 (unit,)).fetchone()[0]
                    self.assertTrue(db.execute(
                        "SELECT 1 FROM UnitPromotionClassSets WHERE PromotionClassType=? "
                        "AND UnitPromotionDisciplineType='DISCIPLINE_ANTHRO_CARGO_HANDLING'",
                        (promotion_class,)).fetchall())
                    for rank in range(2, 7):
                        earned = [f"PROMOTION_ANTHRO_CARGO_{r}" for r in range(2, rank + 1)]
                        self.assertEqual(capacity(db, unit, earned * 2)[0],
                                         (max(baseline, rank),) * 2)
                    legacy = ["PROMOTION_FLEET_FLOTILLA", "PROMOTION_SQUADRON_FLIGHT_DECK"]
                    self.assertEqual(capacity(db, unit, legacy)[0], (min(6, baseline + 2),) * 2)
                    self.assertEqual(capacity(db, unit, earned + legacy)[0], (6, 6))
            supply = "UNIT_ANTHRO_SUPPLY_LINE"
            self.assertEqual(capacity(db, supply, ["PROMOTION_ANTHRO_BAGGAGE_TRAIN"])[0], (2, 2))
            self.assertEqual(capacity(db, supply, ["PROMOTION_ANTHRO_BAGGAGE_TRAIN",
                                                  "PROMOTION_ANTHRO_RESERVE_WAGONS"])[0], (3, 3))
    def test_active_class_ability_grants_native_land_packing(self):
        self.assertEqual(EFFECTS.tag, "{GameEffects}GameEffects")
        modifiers = {node.get("id"): node for node in EFFECTS.findall("e:Modifier", NS)}
        self.assertEqual(set(modifiers), {"MOD_ANTHRO_NAVAL_TRANSPORT", "MOD_ANTHRO_FOUNDER_PLAYERS",
                                          "MOD_ANTHRO_FOUNDER_EMBARKATION", "MOD_ANTHRO_FOUNDER_RECOVERY"})
        modifier = modifiers["MOD_ANTHRO_NAVAL_TRANSPORT"]
        self.assertEqual((modifier.get("collection"), modifier.get("effect")),
                         ("COLLECTION_OWNER", "EFFECT_UNIT_ADJUST_ABILITY"))
        self.assertEqual([(a.get("name"), a.text) for a in modifier.findall("e:Argument", NS)],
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

    def test_founders_keep_direct_water_crossing_while_other_land_units_need_transports(self):
        modifiers = {node.get("id"): node for node in EFFECTS.findall("e:Modifier", NS)}
        attach = modifiers["MOD_ANTHRO_FOUNDER_PLAYERS"]
        self.assertEqual((attach.get("collection"), attach.get("effect")),
                         ("COLLECTION_ALL_PLAYERS", "EFFECT_ATTACH_MODIFIERS"))
        self.assertEqual([item.strip() for item in attach.findtext(
            "e:Argument[@name='ModifierId']", namespaces=NS).split(",")],
            ["MOD_ANTHRO_FOUNDER_EMBARKATION", "MOD_ANTHRO_FOUNDER_RECOVERY"])
        for name, effect in (("MOD_ANTHRO_FOUNDER_EMBARKATION", "EFFECT_UNIT_ADJUST_EMBARKATION_TYPE"),
                             ("MOD_ANTHRO_FOUNDER_RECOVERY", "EFFECT_UNIT_ADJUST_HEAL_PER_TURN")):
            modifier = modifiers[name]
            self.assertEqual((modifier.get("collection"), modifier.get("effect")),
                             ("COLLECTION_PLAYER_UNITS", effect))
            self.assertEqual([req.findtext("e:Argument[@name='Tag']", namespaces=NS) for req in
                              modifier.findall("e:SubjectRequirements/e:Requirement", NS)],
                             ["UNIT_CLASS_CREATE_TOWN"], name)
        self.assertEqual(modifiers["MOD_ANTHRO_FOUNDER_EMBARKATION"].findtext(
            "e:Argument[@name='EmbarkationType']", namespaces=NS), "UNIT_EMBARKATION_ANTHRO_FOUNDER")
        self.assertEqual(modifiers["MOD_ANTHRO_FOUNDER_EMBARKATION"].get("permanent"), "true")
        recovery = modifiers["MOD_ANTHRO_FOUNDER_RECOVERY"]
        self.assertEqual(recovery.findtext("e:Argument[@name='Amount']", namespaces=NS), "50")
        self.assertEqual([part.strip() for part in recovery.findtext(
            "e:Argument[@name='TerritoryTypes']", namespaces=NS).split(",")],
            ["FRIENDLY_TERRITORY", "NEUTRAL_TERRITORY", "ENEMY_TERRITORY"])
        for age, (db, before, _, _) in self.samples.items():
            with self.subTest(age=age):
                self.assertEqual({tuple(r) for r in db.execute(
                    "SELECT EmbarkationType, TerrainType FROM EmbarkationValidTerrains")},
                    {("UNIT_EMBARKATION_ANTHRO_FOUNDER", "TERRAIN_NAVIGABLE_RIVER"),
                     ("UNIT_EMBARKATION_ANTHRO_FOUNDER", "TERRAIN_COAST"),
                     ("UNIT_EMBARKATION_ANTHRO_FOUNDER", "TERRAIN_OCEAN")},
                    "only the founder whitelist remains; every native embarkation type stays landlocked")
                self.assertTrue(db.execute("SELECT 1 FROM Types WHERE Type='UNIT_EMBARKATION_ANTHRO_FOUNDER' "
                                           "AND Kind='KIND_EMBARKATION'").fetchone())
                self.assertTrue(db.execute("SELECT 1 FROM UnitEmbarkationTypes WHERE "
                                           "EmbarkationType='UNIT_EMBARKATION_ANTHRO_FOUNDER'").fetchone())
                self.assertTrue(db.execute("SELECT 1 FROM GameModifiers WHERE "
                                           "ModifierId='MOD_ANTHRO_FOUNDER_PLAYERS'").fetchone())
                founders = [r[0] for r in db.execute(
                    "SELECT Type FROM TypeTags WHERE Tag='UNIT_CLASS_CREATE_TOWN'")]
                self.assertIn("UNIT_SETTLER", founders)
                self.assertTrue(any(unit != "UNIT_SETTLER" for unit in founders),
                                "unique founder replacements share the crossing")

    def test_embarkation_whitelist_removal_includes_navigable_rivers_and_is_idempotent(self):
        for age, (db, _, _, snapshot) in self.samples.items():
            with self.subTest(age=age):
                self.assertIn(("UNIT_EMBARKATION_INLAND_WATER", "TERRAIN_NAVIGABLE_RIVER"),
                              snapshot["EmbarkationValidTerrains"])
                self.assertFalse([row for row in rows(db, "EmbarkationValidTerrains")
                                  if row[0] != "UNIT_EMBARKATION_ANTHRO_FOUNDER"])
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
                if any(re.search(
                                 r"\b(?:TypeTags|UnitClass_Abilities|Unit_Abilities)\b|<Units\b|"
                                 r'\b(?:INSERT(?:\s+OR\s+\w+)?|REPLACE)\s+INTO\s+"?Units\b|'
                                 r'\bUPDATE\s+"?Units"?\s+SET\b[^;]*\b'
                                 r'(?:Domain|CoreClass|FormationClass|PromotionClass|CanTrain|CanPurchase|MustPurchase)\s*=',
                                 path.read_text(encoding="utf-8")) for path in sources):
                    self.assertGreater(order(PATCH), order(group), group.get("id"))


if __name__ == "__main__":
    unittest.main()
