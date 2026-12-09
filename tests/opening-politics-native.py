"""Verify opening cards, native effect contracts and eligibility in each installed Age."""
import argparse
import importlib
import sqlite3
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
native = importlib.import_module("progression-native")
MOD = native.MOD
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--base", type=Path, default=native.DEFAULT_BASE)
args = parser.parse_args()
ns = {"m": "ModInfo", "g": "GameEffects"}
manifest = ET.parse(MOD / "anthroprocenia.modinfo").getroot()
text_root = ET.parse(MOD / "text" / "en_us" / "OpeningPolitics.xml").getroot()
text_rows = text_root.findall("LocalizedText/Replace")
assert text_rows and text_root.find("EnglishText") is None
translations = {r.get("Tag"): r.findtext("Text") for r in text_rows}
assert len(translations) == len(text_rows)
with sqlite3.connect(":memory:") as localization:
    localization.execute("CREATE TABLE LocalizedText (Language TEXT, Tag TEXT, Text TEXT, "
                         "PRIMARY KEY (Language, Tag))")
    localization.execute("INSERT INTO LocalizedText VALUES ('en_US', "
                         "'LOC_TRAIT_MING_ABILITY_DESCRIPTION', 'Native Ming description')")
    for _ in range(2):
        for row in text_rows:
            assert row.get("Language") == "en_US"
            localization.execute("INSERT OR REPLACE INTO LocalizedText VALUES (?, ?, ?)",
                                 (row.get("Language"), row.get("Tag"), row.findtext("Text")))
        assert localization.execute("SELECT COUNT(*) FROM LocalizedText").fetchone()[0] == len(text_rows)
    assert localization.execute("SELECT Text FROM LocalizedText WHERE Language='en_US' AND "
                                "Tag='LOC_TRAIT_MING_ABILITY_DESCRIPTION'").fetchone()[0] == translations[
                                    "LOC_TRAIT_MING_ABILITY_DESCRIPTION"]
for tag in ("LOC_TRAIT_MING_ABILITY_DESCRIPTION", "LOC_TRAIT_MING_ABILITY_AQ_DESCRIPTION",
            "LOC_TRAIT_MING_ABILITY_MO_DESCRIPTION"):
    assert "+1 [icon:NAR_REW_TRADITION_SLOT] Tradition Slot" not in translations[tag]
if "LOC_TRAIT_LEADER_WASHINGTON_ABILITY_DESCRIPTION" in translations:
    assert "additional [icon:SOCIAL_POLICY] Social Policy slot" not in translations[
        "LOC_TRAIT_LEADER_WASHINGTON_ABILITY_DESCRIPTION"]
native_contracts = {}
native_definitions = {}
for path in native.native_paths(args.base):
    for element in ET.parse(path).getroot().iter():
        if element.tag == "{GameEffects}Modifier":
            native_definitions[element.get("id")] = element
            signature = (element.get("collection"), element.get("effect"))
            native_contracts.setdefault(signature, set()).update(
                child.get("name") for child in element if child.tag == "{GameEffects}Argument")


def slot_grants(identifiers, definitions):
    totals = {"POLICY_CULTURE_SLOT": 0, "TRADITION_CULTURE_SLOT": 0}
    for identifier in identifiers:
        definition = definitions.get(identifier)
        if definition is not None and definition.get("effect") == "EFFECT_PLAYER_GRANT_TRADITION_SLOTS":
            arguments = {a.get("name"): a.text for a in definition.findall("g:Argument", ns)}
            if arguments.get("SlotType") in totals:
                totals[arguments["SlotType"]] += int(arguments["Amount"])
    return totals


def snapshot(db):
    return {table: list(map(tuple, db.execute(f'SELECT * FROM "{table}" ORDER BY 1,2')))
            for table in ("ProgressionTrees", "ProgressionTreeNodes", "ProgressionTreePrereqs",
                          "ProgressionTreeNodeUnlocks", "Traditions", "Constructible_YieldChanges")}


counts = {}
for dlc in (False, True):
    for age in native.AGES:
        db = native.database(args.base, age=age, dlc=dlc)
        native.load_xml(db, MOD / "data" / "starter-content.xml", strict=True)
        # Exercise the real research expansions before the late opening-politics action.
        for file in ("progression-expansion.sql", f"progression-content-{age}.sql"):
            db.executescript((MOD / "data" / file).read_text(encoding="utf-8"))
        before = snapshot(db)
        immediate_before = {table: list(map(tuple, db.execute(f"SELECT * FROM {table}")))
                            for table in ("TraitModifiers", "MementoModifiers", "PlayerModifiers")}
        age_type = "AGE_" + age.upper()
        civs = list(db.execute("SELECT CivilizationType FROM Civilizations WHERE ApexAge=? "
                              "AND StartingCivilizationLevelType='CIVILIZATION_LEVEL_FULL_CIV'", (age_type,)))
        db.executescript((MOD / "data" / f"opening-politics-{age}.sql").read_text(encoding="utf-8"))
        definitions = {m.get("id"): m for m in ET.parse(
            MOD / "data" / f"opening-politics-{age}-gameeffects.xml").getroot().findall("g:Modifier", ns)}
        after = snapshot(db)
        for table in before:
            if table == "Traditions":
                assert [r for r in after[table] if not r[0].startswith("TRADITION_ANTHRO_OPENING_")] == before[table]
            else:
                assert after[table] == before[table], f"Changed unrelated progression/yields: {age}/{table}"
        assert db.execute("SELECT StartingTraditionSlots FROM Ages WHERE AgeType=?", (age_type,)).fetchone()[0] == 0
        for slot in ("POLICY", "TRADITION"):
            identifier = f"MOD_ANTHRO_OPENING_{age.upper()}_{slot}_SLOTS"
            definition = definitions[identifier]
            arguments = {a.get("name"): a.text for a in definition.findall("g:Argument", ns)}
            assert arguments == {"SlotType": slot + "_CULTURE_SLOT", "Amount": "3"}
            assert definition.get("effect") == "EFFECT_PLAYER_GRANT_TRADITION_SLOTS"
            assert definition.get("run-once") == "true" and definition.get("permanent") == "true"
            assert db.execute("SELECT COUNT(*) FROM TraitModifiers WHERE TraitType=? AND ModifierId=?",
                              ("TRAIT_" + age.upper() + "_CIV", identifier)).fetchone()[0] == 1
        policies = list(db.execute("SELECT * FROM Traditions WHERE TraditionType LIKE "
                                  "'TRADITION_ANTHRO_OPENING_POLICY_%'"))
        assert len(policies) == 8
        for table, original_rows in immediate_before.items():
            modifier_column = next(i for i, r in enumerate(db.execute(f"PRAGMA table_info({table})"))
                                   if r[1] == "ModifierId")
            expected = [r for r in original_rows if not any(slot_grants(
                [r[modifier_column]], native_definitions).values())]
            remaining = [tuple(r) for r in db.execute(f"SELECT * FROM {table}")
                         if not r[modifier_column].startswith(("MOD_ANTHRO_OPENING_", "TRADITION_ANTHRO_OPENING_"))]
            assert set(remaining) == set(expected), f"Changed non-starting attachment: {table}/{age}"
        combined_definitions = {**native_definitions, **definitions}
        for civ, in civs:
            traits = {r[0] for r in db.execute("SELECT TraitType FROM CivilizationTraits WHERE CivilizationType=?", (civ,))}
            assert "TRAIT_" + age.upper() + "_CIV" in traits
            eligible = list(db.execute("SELECT * FROM Traditions WHERE TraitType IN "
                                      "(SELECT TraitType FROM CivilizationTraits WHERE CivilizationType=?) "
                                      "AND TraditionType LIKE 'TRADITION_ANTHRO_OPENING_%'", (civ,)))
            assert len(eligible) == 14, (age, civ, len(eligible))
            assert sum(r["CultureSlotType"] == "TRADITION_CULTURE_SLOT" for r in eligible) == 6
            assert sum(r["CultureSlotType"] == "POLICY_CULTURE_SLOT" for r in eligible) == 8
            immediate = [r[0] for r in db.execute("SELECT ModifierId FROM TraitModifiers WHERE TraitType IN "
                         "(SELECT TraitType FROM CivilizationTraits WHERE CivilizationType=?)", (civ,))]
            # Include every leader and every optional memento simultaneously:
            # none may add an unbudgeted immediate slot after normalization.
            immediate += [r[0] for r in db.execute("SELECT tm.ModifierId FROM TraitModifiers tm WHERE tm.TraitType IN "
                         "(SELECT TraitType FROM LeaderTraits)")]
            immediate += [r[0] for r in db.execute("SELECT ModifierId FROM MementoModifiers")]
            immediate += [r[0] for r in db.execute("SELECT ModifierId FROM PlayerModifiers")]
            assert slot_grants(immediate, combined_definitions) == {
                "POLICY_CULTURE_SLOT": 3, "TRADITION_CULTURE_SLOT": 3}, (age, civ)
        cards = list(db.execute("SELECT * FROM Traditions WHERE TraditionType LIKE 'TRADITION_ANTHRO_OPENING_%'"))
        assert len(cards) == len(civs) * 6 + 8
        assert len({translations[c["Name"]] for c in cards}) == len(cards)
        for card in cards:
            identifier = card["TraditionType"]
            assert card["IgnoreInitializeUnlock"] == 1 and card["AllowInitializeAdvancedStart"] == 1
            assert card["AgeType"] == age_type and not card["IsCrisis"] and not card["ObsoletesTraditionType"]
            assert not db.execute("SELECT 1 FROM ProgressionTreeNodeUnlocks WHERE TargetType=?", (identifier,)).fetchone()
            unlock = definitions[identifier + "_UNLOCK"]
            assert unlock.get("effect") == "EFFECT_PLAYER_UNLOCK_TRADITION"
            assert unlock.get("run-once") == "true" and unlock.get("permanent") == "true"
            assert unlock.find("g:Argument", ns).text == identifier
            assert db.execute("SELECT 1 FROM TraitModifiers WHERE TraitType=? AND ModifierId=?",
                              (card["TraitType"], identifier + "_UNLOCK")).fetchone()
            bonuses = list(db.execute("SELECT ModifierId FROM TraditionModifiers WHERE TraditionType=?", (identifier,)))
            assert len(bonuses) == 1 and bonuses[0][0] == identifier + "_YIELD"
            bonus = definitions[bonuses[0][0]]
            arguments = {a.get("name"): a.text for a in bonus.findall("g:Argument", ns)}
            assert bonus.get("effect") == "EFFECT_PLAYER_ADJUST_CONSTRUCTIBLE_YIELD"
            assert bonus.get("permanent") is None and bonus.get("run-once") is None
            target, yield_type = arguments["ConstructibleType"], arguments["YieldType"]
            building = db.execute("SELECT c.*,b.TraitType FROM Constructibles c JOIN Buildings b "
                                  "USING(ConstructibleType) WHERE c.ConstructibleType=?", (target,)).fetchone()
            assert building and not building["RequiresUnlock"] and not building["TraitType"]
            assert building["Age"] in (None, age_type)
            assert not db.execute("SELECT 1 FROM ProgressionTreeNodeUnlocks WHERE TargetType=?", (target,)).fetchone()
            assert not db.execute("SELECT 1 FROM Constructible_YieldChanges WHERE ConstructibleType=? "
                                  "AND YieldType=? AND YieldChange<>0", (target, yield_type)).fetchone()
            description = translations[card["Description"]]
            assert description.startswith(f"+1 [icon:{yield_type}] {yield_type.removeprefix('YIELD_').title()} to ")
            assert "slotted" not in description.lower() and arguments["Amount"] == "1"
            assert arguments["Tooltip"] == card["Name"]
        for definition in definitions.values():
            signature = (definition.get("collection"), definition.get("effect"))
            assert signature in native_contracts, f"Unproven native effect/collection: {signature}"
            arguments = {a.get("name") for a in definition.findall("g:Argument", ns)}
            assert arguments <= native_contracts[signature], (signature, arguments)
            assert not definition.findall("g:SubjectRequirements", ns) and not definition.findall("g:OwnerRequirements", ns)
        group = manifest.find(f"m:ActionGroups/m:ActionGroup[@id='opening-politics-{age}']", ns)
        assert group is not None and group.get("criteria") == age and group.get("scope") == "game"
        assert group.findtext("m:Properties/m:LoadOrder", namespaces=ns) == "28100"
        assert [i.text for i in group.findall("m:Actions/m:UpdateDatabase/m:Item", ns)] == [
            f"data/opening-politics-{age}.sql", f"data/opening-politics-{age}-gameeffects.xml"]
        assert group.findtext("m:Actions/m:UpdateText/m:Item", namespaces=ns) == "text/en_us/OpeningPolitics.xml"
        counts[(age, dlc)] = (len(civs), len(civs) * 6, 8)

generated = [MOD / "data" / f"opening-politics-{age}{suffix}"
             for age in native.AGES for suffix in (".sql", "-gameeffects.xml")]
generated.append(MOD / "text" / "en_us" / "OpeningPolitics.xml")
before_regeneration = {path: path.read_bytes() for path in generated}
importlib.import_module("build-opening-politics").generate(args.base)
assert {path: path.read_bytes() for path in generated} == before_regeneration, "Opening outputs changed on regeneration"

print("PASS: all-Age native schemas/effects, aggregate DATA grants 3+3 with age defaults zero, "
      "native immediate leader/civ/memento grants normalized, one-shot grants/unlocks, immediate trait unlocks, "
      "extra yield types on ungated buildings, unchanged later progression, missing-DLC safety:", counts)
