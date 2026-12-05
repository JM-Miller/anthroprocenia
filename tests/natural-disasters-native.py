"""Verify disaster balance against installed native schemas and disaster data."""
from contextlib import closing
import importlib
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
native = importlib.import_module("progression-native")
SQL = (native.MOD / "data" / "natural-disasters.sql").read_text(encoding="utf-8")
CLASSES = {
    "CLASS_FLOOD", "CLASS_VOLCANO", "CLASS_BLIZZARD", "CLASS_DUSTSTORM",
    "CLASS_TORNADO", "CLASS_THUNDERSTORM", "CLASS_HURRICANE",
}


def snapshot(db):
    return {
        row[0]: [tuple(item) for item in db.execute(f'SELECT * FROM "{row[0]}"')]
        for row in db.execute("SELECT name FROM sqlite_master WHERE type='table'")
    }


@unittest.skipUnless(native.DEFAULT_BASE.exists(), "Requires installed native game data")
class NaturalDisasters(unittest.TestCase):
    def test_native_all_ages_and_dlc_scale_only_environmental_frequency_and_damage(self):
        for age in native.AGES:
            for dlc in (False, True):
                with self.subTest(age=age, dlc=dlc), closing(
                    native.database(age=age, dlc=dlc, anthro=False)
                ) as db:
                    before = snapshot(db)
                    events = dict(db.execute("SELECT RandomEventType,EventClass FROM RandomEvents"))
                    frequencies = [dict(row) for row in db.execute("SELECT * FROM RandomEventFrequencies")]
                    damages = [dict(row) for row in db.execute("SELECT * FROM RandomEventDamages")]
                    self.assertTrue(frequencies)
                    self.assertTrue(damages)
                    self.assertEqual(set(events.values()) & CLASSES, CLASSES)
                    db.executescript(SQL)

                    for row in frequencies:
                        expected = row.copy()
                        if events[row["RandomEventType"]] in CLASSES:
                            expected["OccurrencesPerAge"] *= 5
                        actual = db.execute(
                            "SELECT * FROM RandomEventFrequencies "
                            "WHERE RandomEventType=? AND RealismSettingType=?",
                            (row["RandomEventType"], row["RealismSettingType"]),
                        ).fetchone()
                        self.assertEqual(dict(actual), expected)

                    lethal_ranges = 0
                    for row in damages:
                        expected = row.copy()
                        if events[row["RandomEventType"]] in CLASSES and row["DamageType"] in {
                            "CONSTRUCTIBLE_DAMAGED", "UNIT_DAMAGED"
                        }:
                            expected["Percentage"] = min(100, row["Percentage"] * 2)
                            for field in ("MinHP", "MaxHP"):
                                if row[field] is not None:
                                    expected[field] *= 2
                            if row["DamageType"] == "UNIT_DAMAGED" and expected["MaxHP"] >= 100:
                                lethal_ranges += 1
                        actual = db.execute(
                            "SELECT * FROM RandomEventDamages WHERE RandomEventType=? AND DamageType=?",
                            (row["RandomEventType"], row["DamageType"]),
                        ).fetchone()
                        self.assertEqual(dict(actual), expected)
                    self.assertGreater(lethal_ranges, 0)

                    after = snapshot(db)
                    self.assertEqual(before.keys(), after.keys())
                    self.assertEqual(
                        {table for table in before if before[table] != after[table]},
                        {"RandomEventFrequencies", "RandomEventDamages"},
                        "No changes to plague, disaster geography, yields, immunity or unrelated balance",
                    )

    def test_zero_chances_null_hp_and_existing_balance_are_preserved_or_scaled_without_hp_cap(self):
        with closing(native.database(age="antiquity", dlc=False, anthro=False)) as db:
            event = "RANDOM_EVENT_FLOOD_MODERATE"
            db.execute("UPDATE RandomEventFrequencies SET OccurrencesPerAge=0 WHERE RandomEventType=?", (event,))
            db.execute(
                "UPDATE RandomEventDamages SET Percentage=0 WHERE RandomEventType=? "
                "AND DamageType='CONSTRUCTIBLE_DAMAGED'", (event,)
            )
            db.execute(
                "UPDATE RandomEventDamages SET Percentage=76,MinHP=65,MaxHP=90 "
                "WHERE RandomEventType=? AND DamageType='UNIT_DAMAGED'", (event,)
            )
            db.executescript(SQL)
            self.assertEqual({row[0] for row in db.execute(
                "SELECT OccurrencesPerAge FROM RandomEventFrequencies WHERE RandomEventType=?", (event,)
            )}, {0})
            self.assertEqual(tuple(db.execute(
                "SELECT Percentage,MinHP,MaxHP FROM RandomEventDamages "
                "WHERE RandomEventType=? AND DamageType='CONSTRUCTIBLE_DAMAGED'", (event,)
            ).fetchone()), (0, None, None))
            self.assertEqual(tuple(db.execute(
                "SELECT Percentage,MinHP,MaxHP FROM RandomEventDamages "
                "WHERE RandomEventType=? AND DamageType='UNIT_DAMAGED'", (event,)
            ).fetchone()), (100, 130, 180))


if __name__ == "__main__":
    unittest.main()
