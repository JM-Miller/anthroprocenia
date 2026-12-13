"""Verify settlement recruitment against native behavior-tree schema and bindings."""
import importlib
import math
from pathlib import Path
import sys
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
native = importlib.import_module("progression-native")
SQL = (native.MOD / "data" / "ai-settlement.sql").read_text(encoding="utf-8")


class SettlementRecruitment(unittest.TestCase):
    def test_early_founder_production_support_is_major_ai_only_and_ends_at_four_settlements(self):
        ns = {"e": "GameEffects", "m": "ModInfo"}
        effects = ET.parse(native.MOD / "data" / "ai-settlement-gameeffects.xml").getroot()
        modifier = effects.find("e:Modifier", ns)
        self.assertEqual((modifier.get("collection"), modifier.get("effect")),
                         ("COLLECTION_PLAYER_CITIES", "EFFECT_CITY_ADJUST_UNIT_PRODUCTION"))
        gates = {r.get("type"): r for r in modifier.findall("e:OwnerRequirements/e:Requirement", ns)}
        self.assertEqual(gates["REQUIREMENT_PLAYER_IS_HUMAN"].get("inverse"), "true")
        settlements = gates["REQUIREMENT_PLAYER_HAS_X_SETTLEMENTS"]
        self.assertEqual(settlements.get("inverse"), "true")
        args = {a.get("name"): a.text for a in settlements}
        self.assertEqual(args, {"OnlyCities": "false", "OnlyTowns": "false",
                               "OnlyHomelands": "false", "RequiredCount": "4"})
        production = {a.get("name"): a.text for a in modifier.findall("e:Argument", ns)}
        self.assertEqual(production, {"UnitClass": "UNIT_CLASS_CREATE_TOWN", "Percent": "100"})
        for age in native.AGES:
            with self.subTest(age=age), native.database(age=age, anthro=False) as db:
                costs = list(map(tuple, db.execute("SELECT * FROM Unit_Costs")))
                db.executescript(SQL)
                self.assertEqual(list(map(tuple, db.execute("SELECT TraitType FROM TraitModifiers WHERE ModifierId=?",
                                                           (modifier.get("id"),)))),
                                 [("TRAIT_LEADER_MAJOR_CIV",)])
                self.assertEqual(costs, list(map(tuple, db.execute("SELECT * FROM Unit_Costs"))),
                                 "human costs and all unit base costs remain unchanged")
        root = ET.parse(native.MOD / "anthroprocenia.modinfo").getroot()
        group = root.find("m:ActionGroups/m:ActionGroup[@id='ai-settlement']", ns)
        self.assertIsNotNone(group.find(".//m:Item[.='data/ai-settlement-gameeffects.xml']", ns))

    def test_expansion_and_navy_use_strong_major_ai_biases_and_bounded_operations(self):
        for age in native.AGES:
            with self.subTest(age=age), native.database(age=age, anthro=False) as db:
                before_ops = {row["OperationName"]: dict(row) for row in db.execute("SELECT * FROM AiOperationDefs")}
                before_units = [tuple(row) for row in db.execute("SELECT * FROM Units ORDER BY UnitType")]
                before_costs = [tuple(row) for row in db.execute("SELECT * FROM Unit_Costs ORDER BY UnitType,YieldType")]
                db.executescript(SQL)
                biases = [tuple(row) for row in db.execute(
                    "SELECT l.System,f.Item,f.Value,l.LeaderType FROM AiLists l JOIN AiFavoredItems f USING(ListType) "
                    "WHERE l.ListType LIKE 'Anthro %' ORDER BY l.System,f.Item")]
                expected = [
                    ("AiBudgetBiases", "AI_BUDGET_EXPANSION", 1800, "TRAIT_LEADER_MAJOR_CIV"),
                    ("PseudoYieldBiases", "PSEUDOYIELD_NEW_CITY", 1800, "TRAIT_LEADER_MAJOR_CIV"),
                    ("PseudoYieldBiases", "PSEUDOYIELD_STANDING_NAVY_COMBAT_VALUE", 300, "TRAIT_LEADER_MAJOR_CIV"),
                    ("PseudoYieldBiases", "PSEUDOYIELD_STANDING_NAVY_UNIT", 300, "TRAIT_LEADER_MAJOR_CIV"),
                ] + [("UnitBiases", row[0], 3600, "TRAIT_LEADER_MAJOR_CIV") for row in db.execute(
                    "SELECT UnitType FROM Units WHERE FoundCity=1 AND CanTrain=1")
                ] + [("UnitBiases", row[0], 400, "TRAIT_LEADER_MAJOR_CIV") for row in db.execute(
                    "SELECT UnitType FROM Units WHERE Domain='DOMAIN_SEA' AND (CanTrain=1 OR MustPurchase=1)")]
                self.assertEqual(biases, sorted(expected))
                for system, item, _, _ in biases:
                    if system == "PseudoYieldBiases":
                        self.assertTrue(db.execute("SELECT 1 FROM PseudoYields WHERE PseudoYieldType=?", (item,)).fetchone())
                operation = db.execute("SELECT * FROM AiOperationDefs WHERE OperationName='City Founding'").fetchone()
                self.assertEqual((operation["OperationType"], operation["SelfStart"], operation["Priority"]),
                                 ("CITY_FOUNDING", 1, 4))
                self.assertLessEqual(operation["Priority"], db.execute(
                    "SELECT Priority FROM AiOperationDefs WHERE OperationName='City Defense'").fetchone()[0])
                self.assertEqual(db.execute("SELECT Value FROM AiFavoredItems "
                                            "WHERE ListType='BaseOperationsLimits' AND Item=?",
                                            (operation["OperationType"],)).fetchone()[0], 12)
                self.assertEqual(operation["BehaviorTree"], "Settle New Town")
                team = db.execute("SELECT MinUnits,InitialStrengthAdvantage,OngoingStrengthAdvantage "
                                  "FROM AiOperationTeams WHERE OperationName='City Founding' AND TeamName='City Founders'").fetchone()
                self.assertEqual(tuple(team), (1, 0, 0))
                required = db.execute("SELECT ClassTag FROM OpTeamRequirements WHERE TeamName='City Founders' AND MinNumber>0").fetchall()
                self.assertEqual([r[0] for r in required], ["UNIT_CLASS_CREATE_TOWN"])
                self.assertTrue(db.execute("SELECT 1 FROM BehaviorTreeNodes "
                                           "WHERE TreeName=? AND NodeType='CheckSettleLocationValid'",
                                           (operation["BehaviorTree"],)).fetchone())
                for name, row in before_ops.items():
                    if row["OperationType"] == "NAVAL_SUPERIORITY":
                        naval = db.execute("SELECT * FROM AiOperationDefs WHERE OperationName=?", (name,)).fetchone()
                        self.assertGreaterEqual(naval["Priority"], 3)
                        self.assertLess(naval["Priority"], db.execute(
                            "SELECT Priority FROM AiOperationDefs WHERE OperationName='City Defense'").fetchone()[0])
                        self.assertEqual(db.execute("SELECT Value FROM AiFavoredItems WHERE ListType='BaseOperationsLimits' "
                                                    "AND Item='NAVAL_SUPERIORITY'").fetchone()[0], 6)
                    elif name != "City Founding":
                        self.assertEqual(dict(db.execute("SELECT * FROM AiOperationDefs WHERE OperationName=?", (name,)).fetchone()), row)
                self.assertEqual(before_units, [tuple(row) for row in db.execute("SELECT * FROM Units ORDER BY UnitType")])
                self.assertEqual(before_costs, [tuple(row) for row in db.execute("SELECT * FROM Unit_Costs ORDER BY UnitType,YieldType")])
                sites = {(row["Item"], row["StringVal"]): row["Value"] for row in db.execute(
                    "SELECT Item,StringVal,Value FROM AiFavoredItems WHERE ListType='Default Settlement Plot Evaluations'")}
                self.assertTrue(db.execute("SELECT 1 FROM AiLists WHERE ListType='Default Settlement Plot Evaluations' "
                                           "AND LeaderType='TRAIT_LEADER_MAJOR_CIV' AND System='SettlementPlotEvaluations'").fetchone())
                yields = {key[1] for key in sites if key[0] == "Total Yield"}
                self.assertIn("YIELD_FOOD", yields)
                self.assertEqual({sites["Total Yield", y] for y in yields}, {4})
                self.assertEqual((sites["Fresh Water", None], sites["Coastal", None]), (40, 30))
                self.assertEqual({value for key, value in sites.items() if key[0] == "Resource Class"}, {10})
                # Distance from home outweighs any single site bonus: the nearest sound site wins.
                self.assertEqual(sites["Nearest Friendly City", None], -15)
                self.assertEqual(sites["Nearest Enemy City", None], 5)
                biases = [tuple(row) for row in db.execute("SELECT * FROM AiFavoredItems ORDER BY ListType,Item,Value,Favored,StringVal")]
                db.executescript(SQL)
                self.assertEqual(biases, [tuple(row) for row in db.execute(
                    "SELECT * FROM AiFavoredItems ORDER BY ListType,Item,Value,Favored,StringVal")],
                    "nullable native composite keys must not duplicate biases on reload")

    def test_initial_recruitment_deadlines_and_native_backup_sites_in_each_age(self):
        for age in native.AGES:
            with self.subTest(age=age), native.database(age=age, anthro=False) as db:
                before = {tuple(row[:3]): tuple(row) for row in db.execute(
                    "SELECT TreeName,NodeId,DefnId,DefaultData,Tag FROM TreeData")}
                unit_cost = db.execute("SELECT Cost FROM Unit_Costs WHERE UnitType='UNIT_SETTLER' AND YieldType='YIELD_PRODUCTION'").fetchone()[0]
                multiplier = db.execute("SELECT CostMultiplier FROM GameSpeeds WHERE GameSpeedType='GAMESPEED_MARATHON'").fetchone()[0]
                progression = db.execute("SELECT CostProgressionParam1 FROM Units WHERE UnitType='UNIT_SETTLER'").fetchone()[0]
                turns_to_build = math.ceil(unit_cost * multiplier / 100 * (1 + 2 * progression / 100) / 19)
                db.executescript(SQL)
                after = {tuple(row[:3]): tuple(row) for row in db.execute(
                    "SELECT TreeName,NodeId,DefnId,DefaultData,Tag FROM TreeData")}
                site_checks = {r[0] for r in db.execute("SELECT NodeId FROM BehaviorTreeNodes "
                    "WHERE TreeName='Settle New Town' AND NodeType='CheckSettleLocationValid'")}
                self.assertEqual(after.keys() - before.keys(), {("Settle New Town", node, 1) for node in site_checks})
                for node in site_checks:
                    self.assertEqual(after["Settle New Town", node, 0][3:], (None, "SettleLocation"))
                    self.assertEqual(after["Settle New Town", node, 1][3:], ("true", None))
                changed = {key for key in before if before[key] != after[key]}
                deadlines = {("Settle New Town", 7, 3), ("Settle New Town", 8, 3)}
                self.assertEqual(changed, deadlines | {("Settle New Town", 21, 0)})
                for key in deadlines:
                    for deadline_scale in (1, multiplier / 100):
                        self.assertLess(int(before[key][3]) * deadline_scale, turns_to_build)
                        self.assertGreaterEqual(int(after[key][3]) * deadline_scale, turns_to_build)
                    self.assertGreater(int(after[key][3]), 0)
                db.executescript(SQL)
                self.assertEqual(after, {tuple(row[:3]): tuple(row) for row in db.execute(
                    "SELECT TreeName,NodeId,DefnId,DefaultData,Tag FROM TreeData")})

    def test_patch_is_loaded_for_saved_and_new_games_in_every_age(self):
        ns = {"m": "ModInfo"}
        root = ET.parse(native.MOD / "anthroprocenia.modinfo").getroot()
        groups = [group for group in root.findall("m:ActionGroups/m:ActionGroup", ns)
                  if group.find(".//m:Item[.='data/ai-settlement.sql']", ns) is not None]
        self.assertEqual(len(groups), 1)
        self.assertEqual(groups[0].get("scope"), "game")
        self.assertEqual(groups[0].get("criteria"), "always")
        self.assertGreaterEqual(int(groups[0].findtext("m:Properties/m:LoadOrder", namespaces=ns)), 21000)

    def test_settlers_and_border_friction_use_native_values_without_changing_other_units_or_events(self):
        balance = (native.MOD / "data" / "expansion-balance.sql").read_text(encoding="utf-8")
        for age in native.AGES:
            with self.subTest(age=age), native.database(age=age, anthro=False) as db:
                before_units = dict(db.execute("SELECT UnitType, quote(PrereqPopulation)||':'||quote(CostProgressionParam1) FROM Units"))
                before_events = dict(db.execute("SELECT DiplomacyFavorGrievanceEventType, Amount FROM DiplomacyFavorsGrievancesEventsData"))
                founders = {row[0] for row in db.execute(
                    "SELECT u.UnitType FROM Units u JOIN TypeTags t ON t.Type=u.UnitType "
                    "WHERE t.Tag='UNIT_CLASS_CREATE_TOWN'")}
                self.assertIn("UNIT_SETTLER", founders)
                self.assertEqual(before_units["UNIT_SETTLER"].split(":")[0], "5",
                                 "native settlers wait for five population")
                db.executescript(balance)
                self.assertEqual(tuple(db.execute("SELECT PrereqPopulation,CostProgressionParam1 FROM Units WHERE UnitType='UNIT_SETTLER'").fetchone()), (2, 3))
                for unit in founders:
                    self.assertEqual(db.execute("SELECT PrereqPopulation FROM Units WHERE UnitType=?",
                                                (unit,)).fetchone()[0], 2,
                                     f"{unit}: founders need a home settlement of two population")
                after_units = dict(db.execute("SELECT UnitType, quote(PrereqPopulation)||':'||quote(CostProgressionParam1) FROM Units"))
                changed = {key for key in before_units if before_units[key] != after_units[key]}
                self.assertEqual(changed, {unit for unit in founders if before_units[unit].split(":")[0] != "2"} | {"UNIT_SETTLER"},
                                 "only founder prerequisites and the Settler escalation may change")
                after_events = dict(db.execute("SELECT DiplomacyFavorGrievanceEventType, Amount FROM DiplomacyFavorsGrievancesEventsData"))
                self.assertEqual({key for key in before_events if before_events[key] != after_events[key]}, {"HISTORICAL_EVENT_BORDERS_TOUCH"})
                self.assertEqual(after_events["HISTORICAL_EVENT_BORDERS_TOUCH"], before_events["HISTORICAL_EVENT_BORDERS_TOUCH"] * 5 / 2)
                db.executescript(balance)
                self.assertEqual(db.execute("SELECT Amount FROM DiplomacyFavorsGrievancesEventsData WHERE DiplomacyFavorGrievanceEventType='HISTORICAL_EVENT_BORDERS_TOUCH'").fetchone()[0], -25)


if __name__ == "__main__":
    unittest.main()
