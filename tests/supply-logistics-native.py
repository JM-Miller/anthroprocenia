"""Validate supply units and promotions against the native schemas in every Age."""
import importlib
from pathlib import Path
import sys
import sqlite3
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
transport = importlib.import_module("naval-transport-native")
native = transport.native


class SupplyLogistics(unittest.TestCase):
    def test_legacy_capacity_restrictions_preserve_native_subject_requirements(self):
        db = sqlite3.connect(":memory:")
        self.addCleanup(db.close)
        db.executescript("""
            CREATE TABLE Requirements(RequirementId TEXT PRIMARY KEY, RequirementType TEXT, Inverse INTEGER DEFAULT 0);
            CREATE TABLE RequirementArguments(RequirementId TEXT, Name TEXT, Value TEXT);
            CREATE TABLE RequirementSets(RequirementSetId TEXT PRIMARY KEY, RequirementSetType TEXT DEFAULT 'REQUIREMENTSET_TEST_ALL');
            CREATE TABLE RequirementSetRequirements(RequirementSetId TEXT, RequirementId TEXT);
            CREATE TABLE Modifiers(ModifierId TEXT PRIMARY KEY, SubjectRequirementSetId TEXT);
            CREATE TABLE UnitPromotionModifiers(UnitPromotionType TEXT, ModifierId TEXT);
        """)
        effects = ET.parse(native.DEFAULT_BASE / "modules" / "base-standard" / "data" /
                           "unit-promotions-gameeffects.xml").getroot()
        ids = {"MOD_PROMOTION_ARMY_REGIMENTS_CAPACITY", "MOD_PROMOTION_FLEET_FLOTILLA_UNIT_CAPACITY",
               "MOD_PROMOTION_SQUADRON_ADVANCED_LANDING_GROUND_CAPACITY", "MOD_PROMOTION_SQUADRON_FLIGHT_DECK_CAPACITY"}
        originals = {}
        for node in effects:
            modifier = node.get("id")
            if modifier not in ids:
                continue
            tags = [a.text for a in node.findall(
                "{GameEffects}SubjectRequirements/{GameEffects}Requirement/{GameEffects}Argument[@name='Tag']")]
            originals[modifier] = tags
            original_set = "ORIGINAL_" + modifier if tags else None
            db.execute("INSERT INTO Modifiers VALUES (?,?)", (modifier, original_set))
            if original_set:
                db.execute("INSERT INTO RequirementSets(RequirementSetId) VALUES (?)", (original_set,))
            for index, tag in enumerate(tags):
                requirement = modifier + str(index)
                db.execute("INSERT INTO Requirements VALUES (?,'REQUIREMENT_UNIT_TAG_MATCHES',0)", (requirement,))
                db.execute("INSERT INTO RequirementArguments VALUES (?,'Tag',?)", (requirement, tag))
                db.execute("INSERT INTO RequirementSetRequirements VALUES (?,?)", (original_set, requirement))
        self.assertEqual(set(originals), ids)
        sql = (native.MOD / "data" / "supply-logistics.sql").read_text(encoding="utf-8")
        db.executescript(sql[sql.index("-- Existing capacity promotions"):])
        for modifier, original_tags in originals.items():
            rows = db.execute(
                "SELECT a.Value,r.Inverse FROM Modifiers m JOIN RequirementSetRequirements s "
                "ON s.RequirementSetId=m.SubjectRequirementSetId JOIN Requirements r USING(RequirementId) "
                "JOIN RequirementArguments a USING(RequirementId) WHERE m.ModifierId=?", (modifier,)).fetchall()
            self.assertEqual(set(rows), {(tag, 0) for tag in original_tags} |
                             {("UNIT_CLASS_ANTHRO_CARGO_COMMANDER", 1)})
            self.assertTrue(all((tag in original_tags) != bool(inverse) for tag, inverse in rows),
                            "ordinary commanders retain their native capacity bonus")
            cargo_tags = set(original_tags) | {"UNIT_CLASS_ANTHRO_CARGO_COMMANDER"}
            self.assertFalse(all((tag in cargo_tags) != bool(inverse) for tag, inverse in rows),
                             "cargo commanders cannot stack a legacy bonus beyond shared ranks")

    def test_native_rosters_cost_scaling_unlocks_and_promotion_trees(self):
        for age in native.AGES:
            with self.subTest(age=age):
                db = native.database(age=age, anthro=False)
                self.addCleanup(db.close)
                transport.prepare(db, age)
                settler = db.execute("SELECT * FROM Units WHERE UnitType='UNIT_SETTLER'").fetchone()
                for unit in ("UNIT_ANTHRO_SUPPLY_LINE", "UNIT_ANTHRO_FOOD_SHIPMENT",
                             "UNIT_ANTHRO_WEAPONS_SHIPMENT"):
                    row = db.execute("SELECT * FROM Units WHERE UnitType=?", (unit,)).fetchone()
                    self.assertIsNotNone(row)
                    self.assertTrue(row["CanTrain"] and row["CanPurchase"])
                    self.assertTrue(row["Packable"], "Supply Lines must remain packable into other commanders")
                    self.assertIsNone(row["TraitType"])
                    self.assertFalse(db.execute(
                        "SELECT 1 FROM ProgressionTreeNodeUnlocks WHERE TargetType=?", (unit,)).fetchall())
                    self.assertEqual(db.execute(
                        "SELECT COUNT(*) FROM AdvancedStartUnits WHERE Age=? AND Unit=?",
                        ("AGE_" + age.upper(), unit)).fetchone()[0], 0 if "WEAPONS" in unit else 1)
                    if "SHIPMENT" in unit:
                        self.assertEqual((row["CoreClass"], row["FormationClass"], row["Packable"]),
                                         (settler["CoreClass"], settler["FormationClass"], settler["Packable"]))
                        self.assertEqual((row["CostProgressionModel"], row["CostProgressionParam1"]),
                                         (settler["CostProgressionModel"], settler["CostProgressionParam1"]))
                        self.assertEqual(db.execute(
                            "SELECT Cost FROM Unit_Costs WHERE UnitType=? AND YieldType='YIELD_PRODUCTION'",
                            (unit,)).fetchone()[0], db.execute(
                            "SELECT Cost FROM Unit_Costs WHERE UnitType='UNIT_SETTLER' "
                            "AND YieldType='YIELD_PRODUCTION'").fetchone()[0])
                for promotion_class in ("PROMOTION_CLASS_ANTHRO_SUPPLY_LINE", "PROMOTION_CLASS_ANTHRO_NAVAL_TRANSPORT"):
                    disciplines = list(db.execute(
                        "SELECT UnitPromotionDisciplineType FROM UnitPromotionClassSets WHERE PromotionClassType=?",
                        (promotion_class,)))
                    self.assertTrue(disciplines, promotion_class)
                    for discipline in disciplines:
                        self.assertTrue(db.execute(
                            "SELECT 1 FROM UnitPromotionDisciplineDetails WHERE UnitPromotionDisciplineType=?",
                            (discipline[0],)).fetchall())


if __name__ == "__main__":
    unittest.main()
