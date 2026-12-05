"""Validate supply units and promotions against the native schemas in every Age."""
import importlib
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
transport = importlib.import_module("naval-transport-native")
native = transport.native


class SupplyLogistics(unittest.TestCase):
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
