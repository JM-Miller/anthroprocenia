"""Native schema/data checks; the XML reader below is not the game-effects engine."""
import importlib
from pathlib import Path
import sqlite3
import sys
import unittest
import zlib
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
native = importlib.import_module("progression-native")
NS = {"m": "ModInfo", "e": "GameEffects"}
MOD = native.MOD
GROUPS = ET.parse(MOD / "anthroprocenia.modinfo").getroot().findall("m:ActionGroups/m:ActionGroup", NS)
FINAL_SQL = (MOD / "data" / "unit-movement-logistics.sql").read_text(encoding="utf-8")
SHIPMENTS = ("UNIT_ANTHRO_FOOD_SHIPMENT", "UNIT_ANTHRO_WEAPONS_SHIPMENT", "UNIT_ANTHRO_CARAVAN")


def order(group):
    return int(group.findtext("m:Properties/m:LoadOrder", "0", NS))


def load_effect_rows(db, path):
    """Represent explicit native XML modifier rows, without simulating collectors."""
    root = ET.parse(path).getroot()
    if root.tag != "{GameEffects}GameEffects":
        native.load_xml(db, path)
        return
    for node in root:
        if node.tag != "{GameEffects}Modifier" or not node.get("effect"):
            continue
        identifier = node.get("id")
        modifier_type = "TEST_XML_" + identifier
        db.execute("INSERT OR REPLACE INTO DynamicModifiers VALUES (?,?,?)",
                   (modifier_type, node.get("collection"), node.get("effect")))
        db.execute("INSERT OR REPLACE INTO Modifiers(ModifierId,ModifierType,Permanent,RunOnce) VALUES (?,?,?,?)",
                   (identifier, modifier_type, node.get("permanent") == "true", node.get("run-once") == "true"))
        db.execute("DELETE FROM ModifierArguments WHERE ModifierId=?", (identifier,))
        for arg in node.findall("e:Argument", NS):
            db.execute("INSERT INTO ModifierArguments(ModifierId,Name,Value) VALUES (?,?,?)",
                       (identifier, arg.get("name"), arg.text))


def before_final(age):
    db = native.database(age=age, anthro=False)
    for path in native.native_paths(native.DEFAULT_BASE, age):
        if ET.parse(path).getroot().tag == "{GameEffects}GameEffects":
            load_effect_rows(db, path)
    for group in sorted(GROUPS, key=order):
        if group.get("scope") != "game" or group.get("criteria") not in ("always", age) or order(group) >= 30000:
            continue
        for item in group.findall("m:Actions/m:UpdateDatabase/m:Item", NS):
            path = MOD / item.text
            if path.suffix == ".sql":
                db.executescript(path.read_text(encoding="utf-8"))
            else:
                load_effect_rows(db, path)
    return db


class CaravanNative(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.samples = {}
        for age in native.AGES:
            cls.samples[age] = before_final(age)
            cls.samples[age].commit()
            cls.addClassCleanup(cls.samples[age].close)

    def database(self, age):
        db = sqlite3.connect(":memory:")
        db.row_factory = sqlite3.Row
        db.create_function("Make_Hash", 1, lambda value: zlib.crc32(str(value).upper().encode()))
        self.samples[age].backup(db)
        self.addCleanup(db.close)
        return db

    def test_every_age_roster_prices_and_progression(self):
        for age in native.AGES:
            with self.subTest(age=age):
                db = self.database(age)
                old_prices = {tuple(r[:2]): r[2] for r in db.execute("SELECT UnitType,YieldType,Cost FROM Unit_Costs")}
                original_moves = dict(db.execute("SELECT UnitType,BaseMoves FROM Units"))
                replacements = dict(db.execute("SELECT CivUniqueUnitType,ReplacesUnitType FROM UnitReplaces"))
                original_routes = list(map(tuple, db.execute("SELECT * FROM Routes")))
                settler = dict(db.execute("SELECT * FROM Units WHERE UnitType='UNIT_SETTLER'").fetchone())
                caravan = dict(db.execute("SELECT * FROM Units WHERE UnitType='UNIT_ANTHRO_CARAVAN'").fetchone())
                weapons = dict(db.execute("SELECT * FROM Units WHERE UnitType='UNIT_ANTHRO_WEAPONS_SHIPMENT'").fetchone())
                for field in ("CoreClass", "FormationClass", "Domain", "UnitMovementClass", "Packable",
                              "CostProgressionModel", "CostProgressionParam1"):
                    self.assertEqual(caravan[field], weapons[field], field)
                    self.assertEqual(caravan[field], settler[field], field)
                self.assertTrue(caravan["CanTrain"] and caravan["CanPurchase"])
                self.assertIsNone(caravan["TraitType"])
                self.assertFalse(db.execute("SELECT 1 FROM ProgressionTreeNodeUnlocks WHERE TargetType=?",
                                            (caravan["UnitType"],)).fetchall())
                for (unit, yield_type), cost in old_prices.items():
                    if unit == SHIPMENTS[1]:
                        self.assertEqual(old_prices[(SHIPMENTS[2], yield_type)], cost)
                tags = {r[0] for r in db.execute("SELECT Tag FROM TypeTags WHERE Type=?", (SHIPMENTS[2],))}
                self.assertTrue({"UNIT_CLASS_NON_COMBAT", "UNIT_CLASS_ANTHRO_CARAVAN", "AGELESS"} <= tags)
                db.executescript(FINAL_SQL)
                expected_moves = {unit: 0 if moves == 0 else
                                  1 + max(0, moves - original_moves.get(replacements.get(unit), moves))
                                  for unit, moves in original_moves.items()}
                for unit, domain in db.execute("SELECT UnitType,Domain FROM Units"):
                    if unit.startswith("UNIT_ANTHRO_RESEARCH_") and domain == "DOMAIN_LAND" and original_moves[unit] > 2:
                        expected_moves[unit] = 2
                self.assertEqual(dict(db.execute("SELECT UnitType,BaseMoves FROM Units")), expected_moves)
                self.assertTrue(any(moves > 1 for moves in expected_moves.values()), "unique advantages survive")
                self.assertEqual(list(map(tuple, db.execute("SELECT * FROM Routes"))), original_routes)
                for (unit, yield_type), cost in old_prices.items():
                    actual = db.execute("SELECT Cost FROM Unit_Costs WHERE UnitType=? AND YieldType=?",
                                        (unit, yield_type)).fetchone()[0]
                    self.assertEqual(actual, max(1, cost // 3) if unit in SHIPMENTS else cost,
                                     (age, unit, yield_type))
                after = dict(db.execute("SELECT * FROM Units WHERE UnitType='UNIT_SETTLER'").fetchone())
                self.assertEqual(after, {**settler, "BaseMoves": 1})
                for unit in SHIPMENTS:
                    row = db.execute("SELECT CostProgressionModel,CostProgressionParam1 FROM Units WHERE UnitType=?",
                                     (unit,)).fetchone()
                    self.assertEqual(tuple(row), (settler["CostProgressionModel"], settler["CostProgressionParam1"]))
                discounted = list(map(tuple, db.execute("SELECT * FROM Unit_Costs")))
                db.executescript(FINAL_SQL)
                self.assertEqual(list(map(tuple, db.execute("SELECT * FROM Unit_Costs"))), discounted)
                self.assertEqual(dict(db.execute("SELECT UnitType,BaseMoves FROM Units")), expected_moves)
                self.assertEqual(db.execute("SELECT Capacity FROM AnthroCargoDefaults WHERE UnitType='UNIT_ANTHRO_SUPPLY_LINE'").fetchone()[0], 1)

    def test_separately_priced_purchases_round_down_and_never_reach_zero(self):
        db = self.database("antiquity")
        for unit, cost in zip(SHIPMENTS, (2, 8, 100)):
            db.execute("INSERT OR REPLACE INTO Unit_Costs VALUES (?,'YIELD_GOLD',?)", (unit, cost))
        db.execute("INSERT OR REPLACE INTO Unit_Costs VALUES ('UNIT_SETTLER','YIELD_GOLD',8)")
        db.executescript(FINAL_SQL)
        for unit, expected in zip(SHIPMENTS, (1, 2, 33)):
            self.assertEqual(db.execute("SELECT Cost FROM Unit_Costs WHERE UnitType=? AND YieldType='YIELD_GOLD'",
                                        (unit,)).fetchone()[0], expected)
        self.assertEqual(db.execute("SELECT Cost FROM Unit_Costs WHERE UnitType='UNIT_SETTLER' AND YieldType='YIELD_GOLD'").fetchone()[0], 8)

    def test_starting_raider_retired_clubman_and_conditional_road_movement(self):
        db = self.database("antiquity")
        db.executescript(FINAL_SQL)
        self.assertFalse(db.execute("SELECT 1 FROM ProgressionTreeNodeUnlocks WHERE TargetType IN "
                                    "('UNIT_ANTHRO_RAIDER','UNIT_ANTHRO_CLUBMAN')").fetchall())
        self.assertEqual(db.execute("SELECT Combat FROM Unit_Stats WHERE UnitType='UNIT_ANTHRO_RAIDER'").fetchone()[0],
                         db.execute("SELECT Combat FROM Unit_Stats WHERE UnitType='UNIT_WARRIOR'").fetchone()[0])
        self.assertEqual(tuple(db.execute("SELECT CanTrain,CanPurchase FROM Units WHERE "
                                         "UnitType='UNIT_ANTHRO_CLUBMAN'").fetchone()), (0, 0))
        for age in native.AGES:
            with self.subTest(age=age):
                db = self.database(age)
                db.executescript(FINAL_SQL)
                load_effect_rows(db, MOD / "data" / "unit-movement-logistics-gameeffects.xml")
                self.assertEqual({row[0] for row in db.execute("SELECT TraitType FROM TraitModifiers WHERE "
                    "ModifierId='MOD_ANTHRO_ROAD_MOVEMENT'")},
                    {"TRAIT_LEADER_MAJOR_CIV", "TRAIT_LEADER_MINOR_CIV", "TRAIT_LEADER_INDEPENDENT"})
        effect = ET.parse(MOD / "data" / "unit-movement-logistics-gameeffects.xml").getroot()[0]
        self.assertEqual(effect.get("collection"), "COLLECTION_PLAYER_UNITS")
        self.assertEqual(effect.get("effect"), "EFFECT_UNIT_ADJUST_MOVEMENT")
        self.assertIsNone(effect.get("permanent"))
        requirement = effect.find("e:SubjectRequirements/e:Requirement", NS)
        self.assertEqual(requirement.get("type"), "REQUIREMENT_PLOT_HAS_ROUTE_TYPE")
        self.assertEqual(requirement.findtext("e:Argument[@name='RouteType']", namespaces=NS), "ROUTE_ROAD")
        self.assertEqual(effect.findtext("e:Argument[@name='Amount']", namespaces=NS), "1")

    def test_base_movement_does_not_modify_promotions_or_restoration_effects(self):
        db = self.database("modern")
        tables = ("Modifiers", "DynamicModifiers", "ModifierArguments", "Requirements", "RequirementSets")
        original = {table: list(map(tuple, db.execute(f"SELECT * FROM {table}"))) for table in tables}
        db.executescript(FINAL_SQL)
        missing_types = db.execute(
            "SELECT d.ModifierType FROM DynamicModifiers d LEFT JOIN Types t ON t.Type=d.ModifierType "
            "WHERE d.ModifierType LIKE 'MODIFIER_ANTHRO_%' "
            "AND (t.Type IS NULL OR t.Kind<>'KIND_MODIFIER')").fetchall()
        self.assertFalse(missing_types, "Custom dynamic modifiers must pass native type-reference validation")
        for table in tables:
            self.assertEqual(list(map(tuple, db.execute(f"SELECT * FROM {table}"))), original[table], table)

    def test_native_backed_graph_retains_commander_radius_owner_not_shipment_owner(self):
        effects = ET.parse(MOD / "data" / "caravan-logistics-gameeffects.xml").getroot()
        nodes = {n.get("id"): n for n in effects}
        shipped = ET.parse(native.DEFAULT_BASE / "modules" / "base-standard" / "data" /
                           "unit-promotions-gameeffects.xml").getroot()
        medic = next(n for n in shipped if n.get("id") == "MOD_PROMOTION_ARMY_FIELD_MEDIC")
        packed_source = ET.parse(native.DEFAULT_BASE / "modules" / "base-standard" / "data" /
                                 "metaprogression-gameeffects.xml").getroot()
        packed = next(r for r in packed_source.iter() if r.get("type") ==
                      "REQUIREMENT_UNIT_HAS_PACKED_UNITS_BY_TAGS_OR_CORE_CLASSES")
        self.assertEqual([a.get("name") for a in packed], ["Tags"])
        for identifier, tag in (("MOD_ANTHRO_CARAVAN_RADIUS", "UNIT_CLASS_ANTHRO_CARAVAN"),
                                ("MOD_ANTHRO_WEAPONS_COMMAND_RADIUS", "UNIT_CLASS_ANTHRO_WEAPONS_SHIPMENT")):
            node = nodes[identifier]
            self.assertEqual(node.get("collection"), medic.get("collection"))
            radius = node.find("e:SubjectRequirements/e:Requirement", NS)
            self.assertEqual(radius.get("type"), "REQUIREMENT_PLOT_IN_COMMAND_RADIUS")
            owner = node.find("e:OwnerRequirements/e:Requirement", NS)
            self.assertEqual(owner.get("type"), packed.get("type"))
            self.assertEqual(owner.findtext("e:Argument[@name='Tags']", namespaces=NS), tag)
            self.assertIsNone(node.get("permanent"), "aura must disappear on unloading, death or moving out of range")
        db = self.database("antiquity")
        bindings = set(map(tuple, db.execute("SELECT UnitAbilityType,ModifierId FROM UnitAbilityModifiers")))
        self.assertIn(("ABILITY_ANTHRO_WEAPONS_SHIPMENT", "MOD_ANTHRO_WEAPONS_COMMAND_RADIUS"), bindings)
        self.assertNotIn(("ABILITY_ANTHRO_WEAPONS_SHIPMENT", "MOD_ANTHRO_WEAPONS_ARMY"), bindings)
        self.assertIn(("ABILITY_ANTHRO_CARAVAN_COMMAND", "MOD_ANTHRO_CARAVAN_RADIUS"), bindings)
        self.assertEqual(db.execute("SELECT UnitClassType FROM UnitClass_Abilities WHERE UnitAbilityType="
                                    "'ABILITY_ANTHRO_CARAVAN_COMMAND'").fetchone()[0], "UNIT_CLASS_ANTHRO_SUPPLY_LINE")

    def test_packed_scout_and_settler_support_targets_and_combined_bonuses(self):
        for age in native.AGES:
            with self.subTest(age=age):
                db = self.database(age)
                db.executescript(FINAL_SQL)
                scouts = {r[0] for r in db.execute(
                    "SELECT Type FROM TypeTags WHERE Tag='UNIT_CLASS_ANTHRO_SCOUT_SUPPORT'")}
                self.assertIn("UNIT_SCOUT", scouts)
                self.assertNotIn("UNIT_GALLEY", scouts)
                settlers = {r[0] for r in db.execute(
                    "SELECT Type FROM TypeTags WHERE Tag='UNIT_CLASS_ANTHRO_SETTLER_SUPPORT'")}
                self.assertEqual(settlers, {r[0] for r in db.execute("SELECT UnitType FROM Units WHERE FoundCity=1")})
                self.assertIn("UNIT_SETTLER", settlers)
                self.assertFalse(set(SHIPMENTS) & settlers)
                for kind in ("SCOUT", "SETTLER"):
                    for stat, effect in (("MOVEMENT", "EFFECT_UNIT_ADJUST_MOVEMENT"), ("SIGHT", "EFFECT_ADJUST_UNIT_SIGHT")):
                        identifier = f"MOD_ANTHRO_{kind}_{stat}_RADIUS"
                        row = db.execute("SELECT d.CollectionType,d.EffectType,a.Value FROM Modifiers m "
                                         "JOIN DynamicModifiers d USING(ModifierType) JOIN ModifierArguments a "
                                         "USING(ModifierId) WHERE m.ModifierId=? AND a.Name='Amount'", (identifier,)).fetchone()
                        self.assertEqual(tuple(row), ("COLLECTION_PLAYER_UNITS", effect, "1"))
                        node = ET.parse(MOD / "data" / "caravan-logistics-gameeffects.xml").getroot().find(
                            f"e:Modifier[@id='{identifier}']", NS)
                        self.assertEqual(node.findtext("e:OwnerRequirements/e:Requirement/e:Argument", namespaces=NS),
                                         f"UNIT_CLASS_ANTHRO_{kind}_SUPPORT")
                        self.assertEqual(node.find("e:SubjectRequirements/e:Requirement", NS).get("type"),
                                         "REQUIREMENT_PLOT_IN_COMMAND_RADIUS")
                        self.assertIsNone(node.get("permanent"))
                        self.assertTrue(db.execute("SELECT 1 FROM UnitAbilityModifiers WHERE UnitAbilityType=? "
                                                   "AND ModifierId=?", (f"ABILITY_ANTHRO_{kind}_COMMAND", identifier)).fetchone())

    def test_dependency_order_and_ai_civilian_formation(self):
        groups = {g.get("id"): g for g in GROUPS}
        self.assertLess(order(groups["realistic-production"]), order(groups["caravan-logistics"]))
        self.assertLess(order(groups["caravan-logistics"]), order(groups["ai-logistics"]))
        self.assertLess(order(groups["ai-logistics"]), order(groups["caravan-ai"]))
        self.assertLess(order(groups["caravan-ai"]), order(groups["naval-transport"]))
        self.assertGreater(order(groups["unit-movement-logistics"]), order(groups["naval-transport"]))
        db = self.database("antiquity")
        self.assertEqual(db.execute("SELECT Value FROM AiFavoredItems WHERE ListType='Anthro Commander Recruitment' "
                                    "AND Item='UNIT_ANTHRO_CARAVAN'").fetchone()[0], 500)
        self.assertTrue(db.execute("SELECT 1 FROM TypeTags WHERE Type='UNIT_ANTHRO_CARAVAN' "
                                   "AND Tag='UNIT_CLASS_ANTHRO_AI_SHIPMENT'").fetchall())
        self.assertEqual(tuple(db.execute("SELECT MinNumber,MaxNumber FROM OpTeamRequirements "
                                          "WHERE ClassTag='UNIT_CLASS_ANTHRO_AI_CARAVAN'").fetchone()), (0, 1))

    def test_field_logistics_targets_every_ranged_weapon_and_packed_missionary_lines(self):
        effects = ET.parse(MOD / "data" / "field-logistics-gameeffects.xml").getroot()
        discovery = effects.find("e:Modifier[@id='MOD_ANTHRO_MISSIONARY_DISCOVERY']", NS)
        self.assertEqual(discovery.get("effect"), "EFFECT_PLAYER_GRANT_YIELD")
        self.assertEqual({a.get("name"): a.text for a in discovery.findall("e:Argument", NS)},
                         {"YieldType": "YIELD_CULTURE", "Amount": "1"})
        repeat = discovery.find("e:SubjectRequirements/e:Requirement", NS)
        self.assertEqual(repeat.get("type"), "REQUIREMENT_PLAYER_PLOTS_REVEALED_ARE_X")
        self.assertEqual({a.get("name"): a.text for a in repeat},
                         {"PlotsRevealed": "1", "Repeatable": "True", "ExcludeSharedVis": "True"})
        for age in native.AGES:
            with self.subTest(age=age):
                db = self.database(age)
                ranged = {r[0] for r in db.execute(
                    "SELECT UnitType FROM Unit_Stats WHERE Range>0 AND (RangedCombat>0 OR Bombard>0)")}
                tagged = {r[0] for r in db.execute(
                    "SELECT Type FROM TypeTags WHERE Tag='UNIT_CLASS_ANTHRO_RANGED_ATTACK'")}
                self.assertEqual(tagged, ranged)
                self.assertTrue(db.execute(
                    "SELECT 1 FROM TypeTags JOIN TypeTags AS siege ON TypeTags.Type=siege.Type "
                    "WHERE TypeTags.Tag='UNIT_CLASS_ANTHRO_RANGED_ATTACK' AND siege.Tag='UNIT_CLASS_SIEGE'").fetchall())
                self.assertTrue(db.execute(
                    "SELECT 1 FROM TraitModifiers WHERE TraitType=? AND ModifierId='MOD_ANTHRO_MISSIONARY_DISCOVERY'",
                    ("TRAIT_" + age.upper() + "_CIV",)).fetchall())
                missionary = db.execute(
                    "SELECT 1 FROM TypeTags WHERE Type='UNIT_MISSIONARY' AND Tag='UNIT_CLASS_ANTHRO_MISSIONARY'").fetchall()
                self.assertEqual(bool(missionary), age == "exploration")
                requirements = dict(db.execute(
                    "SELECT RequirementId,RequirementType FROM RequirementSetRequirements "
                    "JOIN Requirements USING(RequirementId) WHERE RequirementSetId='REQSET_ANTHRO_MISSIONARY_LINES'"))
                self.assertEqual(requirements, {
                    "REQ_ANTHRO_MISSIONARY_LINE": "REQUIREMENT_UNIT_TYPE_MATCHES",
                    "REQ_ANTHRO_PACKED_MISSIONARY": "REQUIREMENT_UNIT_HAS_PACKED_UNITS_BY_TAGS_OR_CORE_CLASSES"})


if __name__ == "__main__":
    unittest.main()
