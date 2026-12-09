"""AI logistics bindings against installed native schema, nodes, all Ages and DLC."""
import importlib
from pathlib import Path
import sys
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
native = importlib.import_module("progression-native")
SQL = (native.MOD / "data" / "ai-logistics.sql").read_text(encoding="utf-8")
NS = {"m": "ModInfo"}
GROUPS = ET.parse(native.MOD / "anthroprocenia.modinfo").getroot().findall(
    "m:ActionGroups/m:ActionGroup", NS)
PATCH = next(group for group in GROUPS if group.get("id") == "ai-logistics")


def order(group):
    return int(group.findtext("m:Properties/m:LoadOrder", default="0", namespaces=NS))


def prepare(age):
    db = native.database(age=age, anthro=False)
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
    return db


def rows(db, table):
    return set(map(tuple, db.execute(f'SELECT * FROM "{table}"')))


class AILogisticsNative(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.samples = {}
        for age in native.AGES:
            db = prepare(age)
            tables = [row[0] for row in db.execute(
                "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'")]
            before = {table: rows(db, table) for table in tables}
            db.executescript(SQL)
            cls.samples[age] = db, before
            cls.addClassCleanup(db.close)

    def test_only_ai_configuration_and_role_tags_change_and_reload_is_idempotent(self):
        changed = {"AiListTypes", "AiLists", "AiFavoredItems", "Tags", "TypeTags",
                   "OpTeamRequirements", "TreeData", "BehaviorTreeNodes", "AiOperationTypes",
                   "BehaviorTrees", "AiTeams", "AiOperationDefs", "AllowedOperations", "AiOperationTeams"}
        for age, (db, before) in self.samples.items():
            with self.subTest(age=age):
                for table in before.keys() - changed:
                    self.assertEqual(rows(db, table), before[table], table)
                first = {table: rows(db, table) for table in changed}
                db.executescript(SQL)
                self.assertEqual({table: rows(db, table) for table in changed}, first)

    def test_recruitment_covers_every_trainable_commander_without_trade_vehicles(self):
        for age, (db, _) in self.samples.items():
            with self.subTest(age=age):
                wanted = {r[0] for r in db.execute(
                    "SELECT UnitType FROM Units WHERE (CanTrain=1 OR (CanPurchase=1 AND MustPurchase=1)) "
                    "AND (Domain='DOMAIN_SEA' OR EXISTS (SELECT 1 FROM TypeTags WHERE Type=UnitType AND Tag='UNIT_CLASS_COMMAND'))")}
                actual = dict(db.execute(
                    "SELECT Item,Value FROM AiFavoredItems WHERE ListType='Anthro Commander Recruitment'"))
                self.assertEqual(actual.keys(), wanted | {"UNIT_ANTHRO_FOOD_SHIPMENT", "UNIT_ANTHRO_WEAPONS_SHIPMENT"})
                self.assertEqual(actual["UNIT_ANTHRO_SUPPLY_LINE"], 800)
                self.assertEqual(actual["UNIT_ANTHRO_FOOD_SHIPMENT"], 900)
                self.assertNotIn("UNIT_TRADE_SHIP", actual)
                self.assertTrue(all(value >= 500 for value in actual.values()))
                for row in db.execute(
                        "SELECT l.LeaderType,l.System,f.Item FROM AiLists l JOIN AiFavoredItems f USING(ListType) "
                        "WHERE l.ListType IN ('Anthro Commander Recruitment','Anthro Commander Value','Anthro Logistics Budget')"):
                    self.assertEqual(row[0], "TRAIT_LEADER_MAJOR_CIV")
                    table, column = {"UnitBiases": ("Units", "UnitType"),
                                     "PseudoYieldBiases": ("PseudoYields", "PseudoYieldType"),
                                     "AiBudgetBiases": ("AiBudgets", "Budget")}[row[1]]
                    self.assertTrue(db.execute(f"SELECT 1 FROM {table} WHERE {column}=?", (row[2],)).fetchone())

    def test_supply_operation_has_bounded_native_recruitment_and_exact_food_packing_roles(self):
        for age, (db, _) in self.samples.items():
            with self.subTest(age=age):
                op = db.execute("SELECT * FROM AiOperationDefs WHERE OperationName='Anthro Supply Depot'").fetchone()
                self.assertEqual((op["SelfStart"], op["TargetType"]), (1, "TARGET_MY_CITY"))
                self.assertLess(op["Priority"], db.execute(
                    "SELECT Priority FROM AiOperationDefs WHERE OperationName='City Defense'").fetchone()[0])
                self.assertEqual(db.execute(
                    "SELECT Value FROM AiFavoredItems WHERE ListType='BaseOperationsLimits' AND Item=?", (op["OperationType"],)).fetchone()[0], 6)
                self.assertEqual(tuple(db.execute(
                    "SELECT MinUnits,MaxUnits FROM AiOperationTeams WHERE OperationName=?", (op["OperationName"],)).fetchone()), (2, 4))
                self.assertEqual({tuple(row) for row in db.execute(
                    "SELECT ClassTag,MinNumber,MaxNumber FROM OpTeamRequirements WHERE TeamName='Anthro Supply Depot'")},
                    {("UNIT_CLASS_ANTHRO_AI_SUPPLY", 1, 1), ("UNIT_CLASS_ANTHRO_AI_FOOD", 1, 2),
                     ("UNIT_CLASS_ANTHRO_AI_WEAPONS", 0, 1)})
                for tag, units in (
                    ("UNIT_CLASS_ANTHRO_AI_SUPPLY", {"UNIT_ANTHRO_SUPPLY_LINE"}),
                    ("UNIT_CLASS_ANTHRO_AI_SHIPMENT", {"UNIT_ANTHRO_FOOD_SHIPMENT", "UNIT_ANTHRO_WEAPONS_SHIPMENT"}),
                ):
                    self.assertEqual({r[0] for r in db.execute("SELECT Type FROM TypeTags WHERE Tag=?", (tag,))}, units)
                data = {(r[0], r[1]): r[2] for r in db.execute(
                    "SELECT NodeId,DefnId,DefaultData FROM TreeData WHERE TreeName='Anthro Supply Depot'")}
                self.assertEqual(data[1, 3], "30")
                self.assertEqual(data[1, 4], "false")
                self.assertEqual(data[3, 4], "false")
                self.assertEqual(data[3, 2], "true", "native ongoing recruitment replaces consumed Food")
                self.assertEqual(data[4, 1], "UNIT_CLASS_ANTHRO_AI_SUPPLY")
                self.assertEqual(data[4, 2], "UNIT_CLASS_ANTHRO_AI_SHIPMENT")
                self.assertEqual(data[5, 0], "1", "native approach stays within the actual supply range")

    def test_all_new_nodes_and_parameters_are_native_and_tree_jumps_are_valid(self):
        for age, (db, _) in self.samples.items():
            with self.subTest(age=age):
                for tree in ("Anthro Supply Depot", "Simple Coastal Defense"):
                    nodes = {row["NodeId"]: dict(row) for row in db.execute(
                        "SELECT * FROM BehaviorTreeNodes WHERE TreeName=?", (tree,))}
                    self.assertEqual(sorted(nodes), list(range(len(nodes))))
                    for node in nodes.values():
                        self.assertTrue(db.execute(
                            "SELECT 1 FROM NodeDefinitions WHERE NodeType=?", (node["NodeType"],)).fetchone())
                        if node["JumpTo"]:
                            self.assertGreater(node["JumpTo"], node["NodeId"])
                            self.assertLessEqual(node["JumpTo"], len(nodes))
                    for data in db.execute("SELECT * FROM TreeData WHERE TreeName=?", (tree,)):
                        node = nodes[data["NodeId"]]
                        # These are the installed runtime's documented node parameters,
                        # not invented script operations or signatures.
                        definition = db.execute(
                            "SELECT * FROM NodeDataDefinitions WHERE NodeType=? AND DefnId=?",
                            (node["NodeType"], data["DefnId"])).fetchone()
                        self.assertIsNotNone(definition, (node, dict(data)))
                        self.assertTrue(definition["UserData"])
                        if definition["DataType"] == "string" and data["DefaultData"].startswith("UNIT_CLASS_"):
                            self.assertTrue(db.execute("SELECT 1 FROM Tags WHERE Tag=?", (data["DefaultData"],)).fetchone())

    def test_converted_ship_tags_do_not_consume_native_fleet_leader_limits(self):
        for age, (db, _) in self.samples.items():
            with self.subTest(age=age):
                leaders = {row[0] for row in db.execute(
                    "SELECT Type FROM TypeTags WHERE Tag='UNIT_CLASS_ANTHRO_AI_FLEET_LEADER'")}
                self.assertIn("UNIT_FLEET_COMMANDER", leaders)
                warships = {row[0] for row in db.execute(
                    "SELECT UnitType FROM Units WHERE Domain='DOMAIN_SEA' AND CoreClass='CORE_CLASS_MILITARY'")}
                self.assertFalse(leaders & warships)
                for team in ("Naval Defense", "Naval Assault"):
                    self.assertIsNone(db.execute(
                        "SELECT 1 FROM OpTeamRequirements WHERE TeamName=? AND ClassTag='UNIT_CLASS_FLEET_COMMANDER'", (team,)).fetchone())
                    self.assertEqual(db.execute(
                        "SELECT MinNumber FROM OpTeamRequirements WHERE TeamName=? AND ClassTag='UNIT_CLASS_ANTHRO_AI_FLEET_LEADER'", (team,)).fetchone()[0], 1)
                op = db.execute("SELECT * FROM AiOperationDefs WHERE OperationName='Coastal Defense'").fetchone()
                self.assertEqual(op["SelfStart"], 1)
                self.assertEqual(db.execute(
                    "SELECT Value FROM AiFavoredItems WHERE ListType='BaseOperationsLimits' AND Item=?", (op["OperationType"],)).fetchone()[0], 6)

    def test_patch_loads_after_supply_and_before_final_naval_pass_for_new_and_saved_games(self):
        self.assertEqual(PATCH.get("scope"), "game")
        self.assertEqual(PATCH.get("criteria"), "always")
        for group in GROUPS:
            if group.get("id") == "supply-logistics":
                self.assertGreater(order(PATCH), order(group))
            if group.get("id") == "naval-transport":
                self.assertLess(order(PATCH), order(group))
        self.assertEqual(PATCH.findtext("m:Actions/m:UpdateDatabase/m:Item", namespaces=NS), "data/ai-logistics.sql")
        self.assertEqual(PATCH.findtext("m:Actions/m:UIScripts/m:Item", namespaces=NS), "ui/units/anthroprocenia-ai-logistics.js")
        naval_sql = (native.MOD / "data" / "naval-transport.sql").read_text(encoding="utf-8")
        for age in native.AGES:
            with self.subTest(age=age), prepare(age) as db:
                db.executescript(SQL)
                leaders = rows(db, "OpTeamRequirements")
                db.executescript(naval_sql)
                self.assertEqual(rows(db, "OpTeamRequirements"), leaders)
                for row in db.execute(
                        "SELECT UnitType FROM Units WHERE (CanTrain=1 OR (CanPurchase=1 AND MustPurchase=1)) "
                        "AND EXISTS (SELECT 1 FROM TypeTags WHERE Type=UnitType AND Tag='UNIT_CLASS_COMMAND')"):
                    self.assertTrue(db.execute(
                        "SELECT 1 FROM AiFavoredItems WHERE ListType='Anthro Commander Recruitment' AND Item=?",
                        (row[0],)).fetchone(), row[0])


if __name__ == "__main__":
    unittest.main()
