import importlib
from pathlib import Path
import sys
import unittest
from unittest.mock import patch
from tempfile import TemporaryDirectory
import xml.etree.ElementTree as ET

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
native = importlib.import_module("progression-native")
ACTION = "DIPLOMACY_ACTION_ANTHRO_SUBJUGATION"


class SubjugationNative(unittest.TestCase):
    def test_map_trading_is_universal_and_ibn_battuta_receives_only_the_targeted_discount(self):
        patch = native.MOD / "data" / "subjugation.xml"
        effects = ET.parse(native.MOD / "data" / "subjugation-gameeffects.xml")
        modifier = effects.find('.//{*}Modifier[@id="ANTHRO_IBN_BATTUTA_FREE_MAPS"]')
        self.assertEqual(modifier.get("effect"), "EFFECT_DIPLOMACY_ADJUST_DIPLOMATIC_ACTION_TYPE_EFFICIENCY")
        arguments = {node.get("name"): node.text for node in modifier.findall("{*}Argument")}
        self.assertEqual(arguments, {"ActionType": "DIPLOMACY_ACTION_TRADE_MAP", "Percent": "100"})
        for age in native.AGES:
            with self.subTest(age=age), native.database(age=age, anthro=False) as db:
                native.load_xml(db, patch, strict=True)
                db.executescript((native.MOD / "data" / "subjugation-rules.sql").read_text(encoding="utf-8"))
                self.assertEqual(db.execute("SELECT RequiresUnlock FROM DiplomacyActions WHERE "
                    "DiplomacyActionType='DIPLOMACY_ACTION_TRADE_MAP'").fetchone()[0], 0)
                rows = {r[0] for r in db.execute("SELECT ModifierId FROM TraitModifiers WHERE "
                    "TraitType='TRAIT_LEADER_IBN_BATTUTA_ABILITY'")}
                self.assertIn("ANTHRO_IBN_BATTUTA_FREE_MAPS", rows)
                self.assertNotIn("IBN_BATTUTA_MOD_TRADE_MAP", rows)

    def test_transport_wording_preserves_identifiers_placeholders_and_final_mod_text(self):
        wording = importlib.import_module("build-transport-wording")
        with TemporaryDirectory() as temp:
            base, mod = Path(temp) / "Base", Path(temp) / "mod"
            source = base / "modules" / "core" / "text" / "en_us"
            target = mod / "text" / "en_us"
            source.mkdir(parents=True)
            target.mkdir(parents=True)
            (source / "UnitText.xml").write_text('<Database><EnglishText>'
                '<Row Tag="LOC_COMMANDER_NAME"><Text>Commander {1_num}</Text></Row>'
                '<Row Tag="LOC_SQUAD"><Text>[icon:COMMANDER] Commanders and commandeering</Text></Row>'
                '</EnglishText></Database>', encoding="utf-8")
            (target / "Override.xml").write_text('<Database><EnglishText>'
                '<Row Tag="LOC_COMMANDER_NAME"><Text>Naval Commander {1_num}</Text></Row>'
                '</EnglishText></Database>', encoding="utf-8")
            with patch.object(native, "MOD", mod):
                result = ET.fromstring(wording.generate(base))
            rows = {r.get("Tag"): r for r in result.findall("./LocalizedText/Replace")}
            self.assertEqual(rows["LOC_COMMANDER_NAME"].findtext("Text"), "Naval Transport Unit {1_num}")
            self.assertEqual(rows["LOC_SQUAD"].findtext("Text"), "[icon:COMMANDER] Transport Units and commandeering")
            self.assertTrue(all(r.get("Language") == "en_US" for r in rows.values()))

    def test_registered_action_and_usable_response_pair_in_every_age(self):
        manifest = ET.parse(native.MOD / 'anthroprocenia.modinfo')
        group = manifest.find('.//{*}ActionGroup[@id="subjugation"]')
        for item in group.findall('.//{*}Item'):
            self.assertTrue((native.MOD / item.text).is_file(), item.text)
        patch = native.MOD / group.findtext('.//{*}UpdateDatabase/{*}Item')
        text = ET.parse(native.MOD / group.findtext('.//{*}UpdateText/{*}Item'))
        tags = {r.get("Tag") for r in text.findall(".//Row") if r.findtext("Text")}
        for node in ET.parse(patch).iter():
            for value in node.attrib.values():
                if value.startswith("LOC_ANTHRO_"):
                    self.assertIn(value, tags)
        for age in native.AGES:
            with self.subTest(age=age), native.database(age=age, anthro=False) as db:
                native.load_xml(db, patch, strict=True)
                self.assertEqual(tuple(db.execute("SELECT AllyOnly, AlwaysNotifyTarget FROM DiplomacyActions "
                    "WHERE DiplomacyActionType=?", (ACTION,)).fetchone()), (1, 1))
                responses = {r[0] for r in db.execute("SELECT DiplomaticResponseType FROM DiplomaticActionResponses "
                    "WHERE DiplomacyActionType=?", (ACTION,))}
                self.assertEqual(responses, {"DIPLOMACY_RESPONSE_ACCEPT", "DIPLOMACY_RESPONSE_REJECT"})
                ops = list(db.execute("SELECT PlayerOperationType, Target1Type, Target2Type FROM DiplomaticProjects_UI_Data "
                    "WHERE DiplomacyActionType IN (?, 'DIPLOMACY_ACTION_RESEARCH_COLLABORATION')", (ACTION,)))
                self.assertEqual(len(ops), 2)
                self.assertEqual(tuple(ops[0]), tuple(ops[1]))


if __name__ == "__main__":
    unittest.main()
