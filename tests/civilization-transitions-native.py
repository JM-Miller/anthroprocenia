"""Verify ancestry-only native and setup rules, including all installed DLC."""
import importlib.util
import json
from pathlib import Path
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("native", ROOT / "tools" / "progression-native.py")
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)
mapping = json.loads((ROOT / "tools" / "civilization-predecessors.json").read_text(encoding="utf-8"))
game_sql = (native.MOD / "data" / "civilization-transitions.sql").read_text(encoding="utf-8")
shell_sql = (native.MOD / "config" / "CivilizationTransitions.sql").read_text(encoding="utf-8")


class CivilizationTransitions(unittest.TestCase):
    def test_taino_descends_from_orinoco_and_modern_successors_descend_from_taino(self):
        with native.frontend_database() as db:
            db.executescript(shell_sql)
            for age, target, source in [
                ("EXPLORATION", "TAINO", "ORINOCO"),
                ("MODERN", "DOMINICAN", "TAINO"),
                ("MODERN", "GRAN_COLOMBIA", "TAINO"),
                ("MODERN", "HAITI", "TAINO"),
            ]:
                with self.subTest(target=target):
                    self.assertIn("ANTHRO_" + source, mapping[age]["ANTHRO_" + target])
                    self.assertIsNotNone(db.execute(
                        "SELECT 1 FROM CivilizationUnlocks WHERE Type=? AND CivilizationType=? AND AgeType=?",
                        ("CIVILIZATION_ANTHRO_" + target, "CIVILIZATION_ANTHRO_" + source, "AGE_" + age)
                    ).fetchone())

    def test_madagascar_is_exploration_with_exactly_three_predecessor_paths(self):
        target = "CIVILIZATION_ANTHRO_MADAGASCAR"
        sources = {"CIVILIZATION_PERSIA", "CIVILIZATION_AKSUM", "CIVILIZATION_ANTHRO_JAVANESE"}
        self.assertEqual(mapping["EXPLORATION"]["ANTHRO_MADAGASCAR"],
                         ["PERSIA", "AKSUM", "ANTHRO_JAVANESE"])
        db = native.database(age="exploration")
        self.addCleanup(db.close)
        db.executescript(game_sql)
        self.assertEqual(db.execute("SELECT ApexAge FROM Civilizations WHERE CivilizationType=?",
                                    (target,)).fetchone()[0], "AGE_EXPLORATION")
        rows = db.execute("""
            SELECT a.Value,q.GameplayUnlock,r.RequirementType,r.Persistent,r.Triggered
            FROM UnlockConfigurationValues u JOIN UnlockRequirements q USING(UnlockType)
            JOIN RequirementSetRequirements x USING(RequirementSetId)
            JOIN Requirements r USING(RequirementId) JOIN RequirementArguments a USING(RequirementId)
            WHERE u.ConfigurationValue=? AND a.Name='CivilizationType'
        """, (target,)).fetchall()
        self.assertEqual(len(rows), 3)
        self.assertEqual({row[0] for row in rows}, sources)
        for row in rows:
            self.assertEqual(tuple(row[1:]), (0, "REQUIREMENT_PLAYER_CIVILIZATION_TYPE_MATCHES", 0, 0))
        antiquity = native.database(age="antiquity")
        self.addCleanup(antiquity.close)
        for source in sources:
            self.assertEqual(antiquity.execute("SELECT ApexAge FROM Civilizations WHERE CivilizationType=?",
                                        (source,)).fetchone()[0], "AGE_ANTIQUITY")
        shell = native.frontend_database()
        self.addCleanup(shell.close)
        shell.executescript(shell_sql)
        self.assertEqual(shell.execute("SELECT Domain FROM Civilizations WHERE CivilizationType=?",
                                       (target,)).fetchone()[0], "ExplorationAgeCivilizations")
        paths = shell.execute("SELECT CivilizationType,AgeType FROM CivilizationUnlocks WHERE Type=?",
                              (target,)).fetchall()
        self.assertEqual(len(paths), 3)
        self.assertEqual({row[0] for row in paths}, sources)
        self.assertEqual({row[1] for row in paths}, {"AGE_EXPLORATION"})
        self.assertEqual(shell.execute("SELECT COUNT(*) FROM LeaderUnlocks WHERE Type=?",
                                       (target,)).fetchone()[0], 0)

    def test_all_native_dlc_and_added_targets_have_only_current_civilization_requirements(self):
        for age in native.AGES:
            with self.subTest(age=age):
                db = native.database(age=age)
                self.addCleanup(db.close)
                db.executescript(game_sql)
                actual = {}
                for row in db.execute("""
                    SELECT u.ConfigurationValue,r.RequirementType,r.Persistent,r.Triggered,
                           a.Name,a.Value,s.RequirementSetType,q.GameplayUnlock
                    FROM UnlockConfigurationValues u JOIN UnlockRequirements q USING(UnlockType)
                    JOIN RequirementSets s USING(RequirementSetId)
                    JOIN RequirementSetRequirements x USING(RequirementSetId)
                    JOIN Requirements r USING(RequirementId)
                    JOIN RequirementArguments a USING(RequirementId)
                    WHERE u.ConfigurationValue IN (SELECT CivilizationType FROM AnthroCivilizationPredecessors)
                """):
                    self.assertEqual(row["RequirementType"], "REQUIREMENT_PLAYER_CIVILIZATION_TYPE_MATCHES")
                    self.assertEqual(row["RequirementSetType"], "REQUIREMENTSET_TEST_ALL")
                    self.assertEqual((row["Persistent"], row["Triggered"], row["GameplayUnlock"]), (0, 0, 0))
                    self.assertEqual(row["Name"], "CivilizationType")
                    actual.setdefault(row["ConfigurationValue"], set()).add(row["Value"])
                targets = {row[0] for row in db.execute("SELECT ConfigurationValue FROM UnlockConfigurationValues")}
                expected = {"CIVILIZATION_" + target: {"CIVILIZATION_" + source for source in sources}
                            for entries in mapping.values() for target, sources in entries.items()
                            if "CIVILIZATION_" + target in targets}
                self.assertEqual(actual, expected)
                total = db.execute("""
                    SELECT COUNT(*) FROM UnlockRequirements WHERE UnlockType IN (
                        SELECT UnlockType FROM UnlockConfigurationValues
                        WHERE ConfigurationValue IN (SELECT CivilizationType FROM AnthroCivilizationPredecessors))
                """).fetchone()[0]
                self.assertEqual(total, sum(map(len, expected.values())), "no extra leader, resource, or narrative alternative")

    def test_setup_ancestry_matches_gameplay_and_has_no_leader_unlock_alternatives(self):
        db = native.frontend_database()
        self.addCleanup(db.close)
        native.load_xml(db, native.DEFAULT_BASE / "modules" / "core" / "config" / "SetupParameters.xml")
        db.execute("UPDATE Parameters SET DefaultValue='1',Hidden=0 WHERE ParameterID='NoCivUnlocks'")
        db.executescript(shell_sql)
        actual = {(row[0], row[1]) for row in db.execute("""
            SELECT Type,CivilizationType FROM CivilizationUnlocks
            WHERE Type IN (SELECT CivilizationType FROM AnthroCivilizationPredecessors)
        """)}
        available = {row[0] for row in db.execute("SELECT CivilizationType FROM Civilizations")}
        expected = {("CIVILIZATION_" + target, "CIVILIZATION_" + source)
                    for entries in mapping.values() for target, sources in entries.items() for source in sources
                    if "CIVILIZATION_" + target in available and "CIVILIZATION_" + source in available}
        self.assertEqual(actual, expected)
        self.assertEqual(db.execute("""
            SELECT COUNT(*) FROM LeaderUnlocks WHERE Kind='KIND_CIVILIZATION'
              AND Type IN (SELECT CivilizationType FROM AnthroCivilizationPredecessors)
        """).fetchone()[0], 0)
        self.assertEqual(tuple(db.execute(
            "SELECT DefaultValue,Hidden FROM Parameters WHERE ParameterID='NoCivUnlocks'").fetchone()), (0, 1))

    def test_required_examples_and_every_installed_source_have_successors_in_the_next_age(self):
        self.assertEqual(set(mapping["EXPLORATION"]["ANTHRO_BYZANTIUM"]), {"ROME", "GREECE", "ANTHRO_THRACE"})
        self.assertEqual(set(mapping["EXPLORATION"]["MAJAPAHIT"]), {"KHMER", "ANTHRO_JAVANESE", "TONGA"})
        db = native.database()
        self.addCleanup(db.close)
        ages = {row[0].removeprefix("CIVILIZATION_"): row[1].removeprefix("AGE_")
                for row in db.execute("SELECT CivilizationType,ApexAge FROM Civilizations WHERE ApexAge IS NOT NULL")}
        outgoing = {source for targets in mapping.values() for sources in targets.values() for source in sources}
        for civ, age in ages.items():
            if age in mapping:
                self.assertIn(civ, mapping[age])
            if age != "MODERN":
                self.assertIn(civ, outgoing)
        for age, targets in mapping.items():
            for target, sources in targets.items():
                for source in sources:
                    if source in ages:
                        self.assertEqual(ages[source], {"EXPLORATION": "ANTIQUITY", "MODERN": "EXPLORATION"}[age],
                                         f"{source} -> {target} cannot skip an Age")

    def test_loading_rules_twice_preserves_unrelated_unlocks_and_localizes_every_new_requirement(self):
        db = native.database()
        self.addCleanup(db.close)
        unrelated = [tuple(row) for row in db.execute(
            "SELECT * FROM UnlockRequirements WHERE UnlockType NOT IN (SELECT UnlockType FROM UnlockConfigurationValues)")]
        for _ in range(2):
            db.executescript(game_sql)
        self.assertEqual(unrelated, [tuple(row) for row in db.execute(
            "SELECT * FROM UnlockRequirements WHERE UnlockType NOT IN (SELECT UnlockType FROM UnlockConfigurationValues)")])
        tags = {row.attrib["Tag"] for row in ET.parse(native.MOD / "text" / "en_us" / "CivilizationTransitions.xml")
                .getroot().findall("EnglishText/Row")}
        for row in db.execute("SELECT Description FROM UnlockRequirements WHERE RequirementSetId GLOB 'REQSET_ANTHRO_PREDECESSOR_*'"):
            self.assertIn(row[0], tags)
        shell = native.frontend_database()
        self.addCleanup(shell.close)
        shell.executescript(shell_sql)
        first = [tuple(row) for row in shell.execute("SELECT * FROM CivilizationUnlocks ORDER BY Type,CivilizationType")]
        shell.executescript(shell_sql)
        self.assertEqual(first, [tuple(row) for row in shell.execute("SELECT * FROM CivilizationUnlocks ORDER BY Type,CivilizationType")])


if __name__ == "__main__":
    unittest.main()
