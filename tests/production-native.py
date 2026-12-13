"""Verify realistic production against installed native schemas and content."""
import importlib
import math
from contextlib import closing
from pathlib import Path
import sys
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
native = importlib.import_module("progression-native")
SQL = (native.MOD / "data" / "realistic-production.sql").read_text(encoding="utf-8")
FACTORS = (1, 2, 3, 4, 6, 12, 24, 48, 60, 5, 10, 20)


def prepare(db, age):
    for file in ("ancient-unit-replacements", "city-development-projects", "progression-expansion",
                 "realistic-speeds", "expansion-balance", "ai-settlement", "supply-logistics", f"calendar-{age}"):
        db.executescript((native.MOD / "data" / f"{file}.sql").read_text(encoding="utf-8"))


def costs(db):
    return {
        **{("UNIT", r[0]): r[1] for r in db.execute("SELECT UnitType,Cost FROM Unit_Costs WHERE YieldType='YIELD_PRODUCTION'")},
        **{("CONSTRUCTIBLE", r[0]): r[1] for r in db.execute("SELECT ConstructibleType,Cost FROM Constructibles")},
        **{("PROJECT", r[0]): r[1] for r in db.execute("SELECT ProjectType,Cost FROM Projects")},
    }


class ProductionPacing(unittest.TestCase):
    def test_native_starters_hit_target_turns_and_all_later_costs_scale_in_every_age_and_speed(self):
        for age in native.AGES:
            with self.subTest(age=age), closing(native.database(age=age)) as db:
                prepare(db, age)
                production = db.execute("SELECT YieldChange FROM Constructible_YieldChanges "
                                        "WHERE ConstructibleType='BUILDING_PALACE' AND YieldType='YIELD_PRODUCTION'").fetchone()[0]
                self.assertEqual(production, 5)
                if age == "antiquity":
                    self.assertEqual(db.execute("SELECT Cost FROM Unit_Costs WHERE UnitType='UNIT_SCOUT' "
                                                "AND YieldType='YIELD_PRODUCTION'").fetchone()[0], 30)
                original = costs(db)
                naval = {row[0] for row in db.execute("SELECT UnitType FROM Units WHERE Domain='DOMAIN_SEA'")}
                for factor in FACTORS:
                    with self.subTest(factor=factor):
                        db.execute("UPDATE GlobalParameters SET Value=? WHERE Name='ANTHRO_REALISTIC_SPEED_FACTOR'", (factor,))
                        db.executescript(SQL)
                        actual = costs(db)
                        starters = {"UNIT": 0, "CONSTRUCTIBLE": 0}
                        # Founders and the provisions priced with them: ten Realistic x1 turns of
                        # an average settlement's output for the Age, before the speed multiplier.
                        founders = {row[0] for row in db.execute(
                            "SELECT Type FROM TypeTags WHERE Tag='UNIT_CLASS_CREATE_TOWN'")} | {
                            "UNIT_ANTHRO_FOOD_SHIPMENT", "UNIT_ANTHRO_WEAPONS_SHIPMENT"}
                        founder_cost = max(1, math.floor(
                            10 / factor * {"antiquity": 11, "exploration": 30, "modern": 60}[age] / 3 + 0.5))
                        self.assertIn("UNIT_SETTLER", founders)
                        for unit in founders:
                            if ("UNIT", unit) in original and original["UNIT", unit] > 0:
                                self.assertEqual(actual["UNIT", unit], founder_cost, unit)
                        for row in db.execute("SELECT * FROM AnthroProductionBaseCosts WHERE Age=?", ("AGE_" + age.upper(),)):
                            if row["Kind"] == "UNIT" and row["Type"] in founders:
                                starters[row["Kind"]] += bool(row["Starter"])
                                continue
                            if row["Starter"]:
                                starters[row["Kind"]] += 1
                                if row["Kind"] == "UNIT" and row["Type"] in naval:
                                    previous = max(1, math.floor(math.ceil(60 / factor) * production / 3 / row["StarterMultiplier"]))
                                    self.assertEqual(actual["UNIT", row["Type"]], 2 * max(1, previous // 4))
                                else:
                                    previous = max(1, math.floor(math.ceil(60 / factor) * production / 3 / row["StarterMultiplier"]))
                                    self.assertEqual(actual[row["Kind"], row["Type"]], max(1, previous // 2), row["Type"])
                            else:
                                previous = max(1, math.floor(original[row["Kind"], row["Type"]] * (10 / 3) / factor))
                                ship = row["Kind"] == "UNIT" and row["Type"] in naval
                                expected = 2 * max(1, previous // 4) if ship else max(1, previous // 2)
                                self.assertEqual(actual[row["Kind"], row["Type"]], expected, row["Type"])
                        if age == "antiquity":
                            self.assertGreaterEqual(starters["UNIT"], 3)
                        else:
                            self.assertEqual(sum(starters.values()), 0)
                        for row in db.execute(
                                "SELECT unit.UnitType, original.Increment, unit.CostProgressionParam1 FROM Units AS unit "
                                "JOIN AnthroProductionBaseCosts AS original ON original.Type=unit.UnitType "
                                "WHERE original.Age=? AND original.Kind='UNIT' AND unit.Domain='DOMAIN_SEA' "
                                "AND unit.CostProgressionModel='COST_PROGRESSION_PREVIOUS_COPIES'", ("AGE_" + age.upper(),)):
                            self.assertEqual(row["CostProgressionParam1"], 2 * (math.floor(row["Increment"] * (10 / 3) / factor) // 4))
                        for table, column, kind in (("Constructibles", "ConstructibleType", "CONSTRUCTIBLE"),
                                                    ("Projects", "ProjectType", "PROJECT")):
                            for row in db.execute(
                                    f"SELECT original.Increment, item.CostProgressionParam1 FROM {table} AS item "
                                    f"JOIN AnthroProductionBaseCosts AS original ON original.Type=item.{column} "
                                    "WHERE original.Age=? AND original.Kind=? "
                                    "AND item.CostProgressionModel='COST_PROGRESSION_PREVIOUS_COPIES'",
                                    ("AGE_" + age.upper(), kind)):
                                self.assertEqual(row["CostProgressionParam1"],
                                                 math.floor(row["Increment"] * (10 / 3) / factor) // 2)

    def test_naval_purchases_double_and_other_purchases_halve_without_compounding_or_charging_free_content(self):
        with closing(native.database(age="antiquity")) as db:
            prepare(db, "antiquity")
            db.executemany("INSERT INTO Unit_Costs(UnitType,YieldType,Cost) VALUES (?, 'YIELD_GOLD', ?)", [
                ("UNIT_SETTLER", 603), ("UNIT_GALLEY", 401), ("UNIT_QUADRIREME", 3), ("UNIT_DHOW", 0), ("UNIT_SCOUT", 777),
            ])
            purchases = {(r[0], r[1]): r[2] for r in db.execute(
                "SELECT UnitType,YieldType,Cost FROM Unit_Costs WHERE YieldType<>'YIELD_PRODUCTION'")}
            free = {key: value for key, value in costs(db).items() if value is not None and value <= 0}
            db.executescript(SQL)
            first = costs(db)
            expected_purchases = {key: max(1, value // 2) if value > 0 else value for key, value in purchases.items()}
            expected_purchases.update({("UNIT_SETTLER", "YIELD_GOLD"): 1500,
                                      ("UNIT_GALLEY", "YIELD_GOLD"): 200, ("UNIT_QUADRIREME", "YIELD_GOLD"): 2})
            actual_purchases = lambda: {(r[0], r[1]): r[2] for r in db.execute(
                "SELECT UnitType,YieldType,Cost FROM Unit_Costs WHERE YieldType<>'YIELD_PRODUCTION'")}
            self.assertEqual(actual_purchases(), expected_purchases)
            self.assertTrue(all(first[key] == value for key, value in free.items()))
            self.assertEqual(tuple(db.execute("SELECT PrereqPopulation,CostProgressionParam1 FROM Units "
                                             "WHERE UnitType='UNIT_SETTLER'").fetchone()), (2, 3))
            commander = db.execute("SELECT Increment FROM AnthroProductionBaseCosts WHERE Type='UNIT_ARMY_COMMANDER'").fetchone()[0]
            self.assertEqual(db.execute("SELECT CostProgressionParam1 FROM Units WHERE UnitType='UNIT_ARMY_COMMANDER'").fetchone()[0],
                             math.floor(commander * 10 / 3) // 2)
            allowances = [int(row[0]) for row in db.execute("SELECT DefaultData FROM TreeData WHERE TreeName='Settle New Town' AND DefnId=3 AND CAST(DefaultData AS INTEGER)>0 "
                                                          "AND NodeId IN (SELECT NodeId FROM BehaviorTreeNodes WHERE TreeName='Settle New Town' "
                                                          "AND NodeType='Operation Recruit Units')")]
            self.assertTrue(allowances)
            self.assertTrue(all(turns >= 120 for turns in allowances))
            db.executescript(SQL)
            self.assertEqual(first, costs(db))
            self.assertEqual(actual_purchases(), expected_purchases)
            db.execute("UPDATE AnthroCalendar SET Age='AGE_EXPLORATION'")
            db.execute("UPDATE Unit_Costs SET Cost=804 WHERE UnitType='UNIT_GALLEY' AND YieldType='YIELD_GOLD'")
            db.executescript(SQL)
            self.assertEqual(actual_purchases()["UNIT_GALLEY", "YIELD_GOLD"], 402)

    def test_changed_age_uses_new_native_costs_and_locked_replacements_are_not_starters(self):
        with closing(native.database(age="antiquity")) as db:
            prepare(db, "antiquity")
            node = db.execute("SELECT ProgressionTreeNodeType FROM ProgressionTreeNodes LIMIT 1").fetchone()[0]
            db.execute("INSERT INTO ProgressionTreeNodeUnlocks(ProgressionTreeNodeType,TargetType,TargetKind) "
                       "VALUES (?, 'UNIT_WARRIOR','KIND_UNIT')", (node,))
            db.executescript(SQL)
            self.assertFalse(db.execute("SELECT Starter FROM AnthroProductionBaseCosts WHERE Type='UNIT_WARRIOR'").fetchone()[0])
            self.assertFalse(db.execute("SELECT Starter FROM AnthroProductionBaseCosts WHERE Type='UNIT_MEDJAY'").fetchone()[0])
            db.execute("UPDATE AnthroCalendar SET Age='AGE_EXPLORATION'")
            db.execute("UPDATE Unit_Costs SET Cost=60 WHERE UnitType='UNIT_SCOUT' AND YieldType='YIELD_PRODUCTION'")
            db.executescript(SQL)
            self.assertEqual(db.execute("SELECT Cost FROM Unit_Costs WHERE UnitType='UNIT_SCOUT' "
                                        "AND YieldType='YIELD_PRODUCTION'").fetchone()[0], 100)

    def test_buildings_without_any_research_gate_share_the_starter_target_and_free_improvements_are_not_queue_items(self):
        with closing(native.database(age="antiquity")) as db:
            prepare(db, "antiquity")
            for building in ("BUILDING_ALTAR", "BUILDING_GRANARY"):
                db.execute("DELETE FROM ProgressionTreeNodeUnlocks WHERE TargetType=?", (building,))
            db.executescript(SQL)
            for building in ("BUILDING_ALTAR", "BUILDING_GRANARY"):
                row = db.execute("SELECT Starter FROM AnthroProductionBaseCosts WHERE Type=?", (building,)).fetchone()
                self.assertEqual(row[0], 1)
                self.assertEqual(db.execute("SELECT Cost FROM Constructibles WHERE ConstructibleType=?", (building,)).fetchone()[0] * 3 / 5, 30)
            for automatic in ("BUILDING_PALACE", "BUILDING_CITY_HALL", "IMPROVEMENT_FARM"):
                self.assertFalse(db.execute("SELECT Starter FROM AnthroProductionBaseCosts WHERE Type=?", (automatic,)).fetchone()[0])

    def test_cost_pass_loads_after_all_sources_in_every_age_including_existing_saves(self):
        ns = {"m": "ModInfo"}
        groups = ET.parse(native.MOD / "anthroprocenia.modinfo").getroot().findall("m:ActionGroups/m:ActionGroup", ns)
        patch = next(group for group in groups if group.find(".//m:Item[.='data/realistic-production.sql']", ns) is not None)
        self.assertEqual((patch.get("scope"), patch.get("criteria")), ("game", "always"))
        order = int(patch.findtext("m:Properties/m:LoadOrder", namespaces=ns))
        for group in groups:
            items = [item.text for item in group.findall(".//m:UpdateDatabase/m:Item", ns)]
            if any(item.startswith(("data/civilizations", "data/realistic-x")) or item in (
                    "data/progression-expansion.sql", "data/realistic-calendar.sql", "data/expansion-balance.sql",
                    "data/city-development-projects.sql", "data/ancient-unit-replacements.sql") for item in items):
                self.assertGreater(order, int(group.findtext("m:Properties/m:LoadOrder", default="0", namespaces=ns)))

    def test_growth_adds_a_resident_about_every_ten_years_at_every_speed(self):
        growth = (native.MOD / "data" / "realistic-growth.sql").read_text(encoding="utf-8")
        reference = {"antiquity": (10, 1.5), "exploration": (25, 2.0), "modern": (40, 2.5)}
        for age in native.AGES:
            with self.subTest(age=age), closing(native.database(age=age)) as db:
                prepare(db, age)
                months = db.execute("SELECT Months FROM AnthroCalendar").fetchone()[0]
                native_row = tuple(db.execute("SELECT Flat,Scalar,Exponent FROM AgeGrowthBalances").fetchone())
                self.assertGreater(native_row[2], 0, "native growth carries a quadratic term")
                base, per_resident = reference[age]
                for factor in FACTORS:
                    with self.subTest(factor=factor):
                        db.execute("UPDATE GlobalParameters SET Value=? WHERE Name='ANTHRO_REALISTIC_SPEED_FACTOR'", (factor,))
                        db.executescript(growth)
                        flat, scalar, exponent = db.execute("SELECT Flat,Scalar,Exponent FROM AgeGrowthBalances").fetchone()
                        turns = 10 / (months * factor / 12)
                        self.assertEqual(exponent, 0)
                        self.assertEqual(flat, max(1, math.floor(turns * base / 3 + 1e-9)))
                        self.assertEqual(scalar, math.floor(turns * per_resident / 3 + 1e-9))
                        # With the reference harvest a new resident arrives in about ten years,
                        # or every turn once a single turn already spans a decade or more.
                        for residents in (1, 10):
                            harvest = base + per_resident * residents
                            years = max(1, 3 * (flat + scalar * residents) / harvest) * months * factor / 12
                            self.assertLessEqual(years, max(10, months * factor / 12) + 1e-9, (factor, residents))
                            if turns >= 4:
                                self.assertGreaterEqual(years, 7, (factor, residents))
                        self.assertFalse(db.execute("SELECT name FROM sqlite_temp_master").fetchall())
        ns = {"m": "ModInfo"}
        groups = ET.parse(native.MOD / "anthroprocenia.modinfo").getroot().findall("m:ActionGroups/m:ActionGroup", ns)
        patch = next(group for group in groups if group.find(".//m:Item[.='data/realistic-growth.sql']", ns) is not None)
        calendar = next(group for group in groups if group.find(".//m:Item[.='data/realistic-calendar.sql']", ns) is not None)
        self.assertEqual((patch.get("scope"), patch.get("criteria")), ("game", "always"))
        self.assertGreater(int(patch.findtext("m:Properties/m:LoadOrder", namespaces=ns)),
                           int(calendar.findtext("m:Properties/m:LoadOrder", namespaces=ns)))


if __name__ == "__main__":
    unittest.main()
