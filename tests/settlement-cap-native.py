"""Settlement capacity against installed native schema, GameEffects and DLC."""
import importlib
from contextlib import closing
from pathlib import Path
import re
import sqlite3
import sys
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
native = importlib.import_module("progression-native")
BASE = native.DEFAULT_BASE
MOD = native.MOD
SQL = (MOD / "data" / "settlement-cap.sql").read_text(encoding="utf-8")
TEXT_SQL = (MOD / "text" / "en_us" / "SettlementCap.sql").read_text(encoding="utf-8")
EFFECT = "EFFECT_PLAYER_ADJUST_SETTLEMENT_CAP"
NS = {"m": "ModInfo"}
MANIFEST = ET.parse(MOD / "anthroprocenia.modinfo").getroot()


def effects(db, age, dlc):
    """Lower native GameEffects into native relational modifier/argument tables.

    The shared native loader handles Database XML only. This adds the native
    effect definitions (including typed arguments), not guessed modifier IDs.
    """
    for path in native.native_paths(BASE, age, dlc):
        if any(path.stem.endswith("-" + suffix) and age != era
               for suffix, era in (("aq", "antiquity"), ("ex", "exploration"), ("mo", "modern"))):
            continue
        for node in ET.parse(path).getroot().iter():
            if not node.tag.endswith("}Modifier") or not node.get("effect"):
                continue
            modifier = node.attrib["id"]
            dynamic = "TEST_NATIVE_" + modifier
            db.execute("INSERT OR REPLACE INTO DynamicModifiers VALUES (?,?,?)",
                       (dynamic, node.attrib["collection"], node.attrib["effect"]))
            db.execute("INSERT OR REPLACE INTO Modifiers "
                       "(ModifierId,ModifierType,Permanent,RunOnce) VALUES (?,?,?,?)",
                       (modifier, dynamic, node.get("permanent") == "true", node.get("run-once") == "true"))
            for arg in node:
                if arg.tag.endswith("}Argument"):
                    db.execute("INSERT OR REPLACE INTO ModifierArguments "
                               "(ModifierId,Name,Value,Type,Extra,SecondExtra) VALUES (?,?,?,?,?,?)",
                               (modifier, arg.attrib["name"], arg.text or "", arg.get("type"),
                                arg.get("extra"), arg.get("second-extra")))


def snapshot(db, table):
    return {tuple(row) for row in db.execute('SELECT * FROM "' + table + '"')}


class SettlementCapNative(unittest.TestCase):
    def test_native_all_ages_base_dlc_and_generated_content(self):
        for age in native.AGES:
            for dlc in (False, True):
                with self.subTest(age=age, dlc=dlc), closing(native.database(age=age, dlc=dlc)) as db:
                    effects(db, age, dlc)
                    for group in sorted(MANIFEST.findall("m:ActionGroups/m:ActionGroup", NS),
                                        key=lambda g: int(g.findtext("m:Properties/m:LoadOrder", "0", NS))):
                        if group.get("scope") != "game" or group.get("criteria") not in ("always", age):
                            continue
                        for item in group.findall("m:Actions/m:UpdateDatabase/m:Item", NS):
                            if item.text.startswith("data/progression-") or item.text == "data/research-costs.sql":
                                db.executescript((MOD / item.text).read_text(encoding="utf-8"))
                    before = {tuple(r[:2]): tuple(r) for r in db.execute("SELECT * FROM ModifierArguments")}
                    target = {r[0] for r in db.execute(
                        "SELECT m.ModifierId FROM Modifiers m JOIN DynamicModifiers d "
                        "ON m.ModifierType=d.ModifierType WHERE d.EffectType=?", (EFFECT,))}
                    unchanged = {t: snapshot(db, t) for t in
                                 ("Modifiers", "DynamicModifiers", "GlobalParameters", "RequirementArguments")}
                    db.executescript(SQL)
                    after = {tuple(r[:2]): tuple(r) for r in db.execute("SELECT * FROM ModifierArguments")}
                    self.assertEqual(before.keys(), after.keys())
                    changed = []
                    for key, old in before.items():
                        new = after[key]
                        amount = float(old[5]) if key[0] in target and key[1] == "Amount" else 0
                        self.assertEqual(new[:5], old[:5], key)
                        if amount > 0:
                            self.assertEqual(float(new[5]), amount * 3, key)
                            changed.append(key[0])
                        else:
                            self.assertEqual(new, old, key)
                    for table, rows in unchanged.items():
                        self.assertEqual(snapshot(db, table), rows, table)
                    self.assertGreater(len(changed), 20)
                    self.assertTrue(any("ANTHRO" in key for key in changed))
                    self.assertTrue(any("ATTRIBUTE" in key for key in changed))
                    self.assertIn("XERXES_MOD_SETTLEMENT_CAP", changed)
                    self.assertIn("MEMENTO_AUGUSTUS_CORONA_CIVICA_MODIFIER_1", changed)
                    suffix = {"antiquity": "AQ", "exploration": "EX", "modern": "MO"}[age]
                    self.assertIn(f"MOD_{suffix}_SETTLEMENT_CAP_INCREASE", changed)
                    self.assertIn(f"MOD_CIVIC_{suffix}_ATTRIBUTE_EXPANSIONIST_SETTLEMENT_CAP_INCREASE", changed)
                    base_cap = {"antiquity": 9, "exploration": 24, "modern": 48}[age]
                    self.assertEqual(float(after["TRAIT_INITIAL_SETTLEMENT_CAP", "Amount"][5]), base_cap)
                    if age != "antiquity":
                        self.assertEqual(after["TRAIT_INITIAL_SETTLEMENT_CAP", "Minimum"],
                                         before["TRAIT_INITIAL_SETTLEMENT_CAP", "Minimum"])
                        self.assertTrue(any("CARD_" in key for key in changed))
                    if age == "exploration":
                        self.assertIn("MOD_EL_ESCORIAL_SETTLEMENT_CAP", changed)
                        self.assertEqual(after["REVOLUTIONARY_TRIBUNAL_MOD_SC", "Amount"],
                                         before["REVOLUTIONARY_TRIBUNAL_MOD_SC", "Amount"])
                    if dlc:
                        self.assertIn("MEMENTO_ALEXANDER_DIADEM_MODIFIER_SETTLEMENT_LIMIT", changed)
                        self.assertEqual(after["TRAIT_LESS_SETTLEMENT_CAP", "Amount"],
                                         before["TRAIT_LESS_SETTLEMENT_CAP", "Amount"])
                    db.executescript(SQL)
                    self.assertEqual(after, {tuple(r[:2]): tuple(r) for r in db.execute("SELECT * FROM ModifierArguments")})

    def test_new_dynamic_types_preserve_scaling_metadata_and_penalties(self):
        with closing(native.database(age="exploration", anthro=False)) as db:
            db.execute("INSERT INTO DynamicModifiers VALUES ('TEST_CAP','COLLECTION_OWNER',?)", (EFFECT,))
            for name, value in (("POSITIVE", "2"), ("NEGATIVE", "-2"), ("ZERO", "0")):
                db.execute("INSERT INTO Modifiers (ModifierId,ModifierType) VALUES (?,'TEST_CAP')", (name,))
                db.execute("INSERT INTO ModifierArguments (ModifierId,Name,Value,Type,Extra,SecondExtra) "
                           "VALUES (?,'Amount',?,'ScaleByGameAge','100','preserve')", (name, value))
            db.executescript(SQL)
            for name, value in (("POSITIVE", "6"), ("NEGATIVE", "-2"), ("ZERO", "0")):
                self.assertEqual(tuple(db.execute(
                    "SELECT Value,Type,Extra,SecondExtra FROM ModifierArguments WHERE ModifierId=?", (name,)).fetchone()),
                    (value, "ScaleByGameAge", "100", "preserve"))
            # A later insertion gets one scaling pass; an existing row never gets 9x.
            db.execute("INSERT INTO Modifiers (ModifierId,ModifierType) VALUES ('LATE','TEST_CAP')")
            db.execute("INSERT INTO ModifierArguments (ModifierId,Name,Value) VALUES ('LATE','Amount','4')")
            db.executescript(SQL)
            self.assertEqual(db.execute("SELECT Value FROM ModifierArguments WHERE ModifierId='LATE'").fetchone()[0], "12")
            self.assertEqual(db.execute("SELECT Value FROM ModifierArguments WHERE ModifierId='POSITIVE'").fetchone()[0], "6")

    def test_native_and_generated_localization_is_precise_and_idempotent(self):
        with closing(sqlite3.connect(":memory:")) as db:
            db.executescript((BASE / "Assets" / "schema" / "localization" / "schema-loc-10.sql")
                             .read_text(encoding="utf-8-sig"))
            paths = list(BASE.glob("modules/*/text/en_us/*.xml"))
            paths += list((BASE.parent / "DLC").glob("*/modules/text/en_us/*.xml"))
            paths += list((MOD / "text" / "en_us").glob("*.xml"))
            for path in paths:
                for row in ET.parse(path).getroot().iter("Row"):
                    text = row.findtext("Text")
                    if row.get("Tag") and text:
                        db.execute("INSERT OR IGNORE INTO LocalizedText(Language,Tag,Text) VALUES ('en_US',?,?)",
                                   (row.get("Tag"), text))
            sample = "+17 [icon:SETTLEMENT_LIMIT]; +2 [icon:YIELD_GOLD]; -2 [icon:SETTLEMENT_LIMIT]; +{1_Amount} Settlement Limit."
            db.execute("INSERT INTO LocalizedText VALUES ('en_US','TEST',?,NULL,NULL)", (sample,))
            db.execute("INSERT INTO LocalizedText VALUES ('fr_FR','TEST',?,NULL,NULL)", (sample,))
            before = {(r[0], r[1]): r[2] for r in db.execute("SELECT Language,Tag,Text FROM LocalizedText")}
            db.executescript(TEXT_SQL)
            after = {(r[0], r[1]): r[2] for r in db.execute("SELECT Language,Tag,Text FROM LocalizedText")}
            changed = 0
            pattern = r"\+([1-9][0-9]*)(?= (?:\[icon:SETTLEMENT_LIMIT\]|Settlement Limit))"
            for key, text in before.items():
                expected = re.sub(pattern, lambda m: "+" + str(int(m[1]) * 3), text) if key[0] == "en_US" else text
                self.assertEqual(after[key], expected, key)
                changed += after[key] != text
            self.assertGreater(changed, 80)
            self.assertTrue(any("ANTHRO" in key[1] and after[key] != text for key, text in before.items()))
            db.executescript(TEXT_SQL)
            self.assertEqual(after, {(r[0], r[1]): r[2] for r in db.execute("SELECT Language,Tag,Text FROM LocalizedText")})

    def test_manifest_runs_after_every_other_gameplay_sql_group(self):
        groups = MANIFEST.findall("m:ActionGroups/m:ActionGroup", NS)
        cap = next(g for g in groups if g.get("id") == "settlement-cap")
        self.assertEqual((cap.get("scope"), cap.get("criteria")), ("game", "always"))
        order = int(cap.findtext("m:Properties/m:LoadOrder", namespaces=NS))
        for group in groups:
            if group is not cap and group.get("scope") == "game" and group.find("m:Actions/m:UpdateDatabase", NS) is not None:
                self.assertGreater(order, int(group.findtext("m:Properties/m:LoadOrder", "0", NS)), group.get("id"))
        for scope in ("game", "shell"):
            self.assertTrue(any(g.get("scope") == scope and g.get("criteria") == "always"
                                and g.find(".//m:UpdateText/m:Item[.='text/en_us/SettlementCap.sql']", NS) is not None
                                for g in groups))


if __name__ == "__main__":
    unittest.main()
