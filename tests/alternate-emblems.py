"""Verify complete, distinct, mounted artwork for every civilization emblem choice."""
import hashlib
import json
from pathlib import Path
import unittest
import xml.etree.ElementTree as ET
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
MOD = ROOT / "anthroprocenia"
PREFIX = "fs://game/anthroprocenia/"


def registry(name):
    source = (MOD / "ui" / "map" / "anthroprocenia-unit-art.js").read_text(encoding="utf-8")
    marker = f"export const {name} = "
    return json.JSONDecoder().raw_decode(source.split(marker, 1)[1])[0]


def silhouette(relative):
    with Image.open(MOD / relative) as image:
        image.load()
        if image.format != "PNG" or image.mode != "RGBA":
            raise AssertionError(f"{relative}: requires an original RGBA PNG")
        alpha = image.getchannel("A")
    bounds = alpha.point(lambda value: 255 if value >= 32 else 0).getbbox()
    if not bounds or min(bounds[:2]) == 0 or bounds[2] == alpha.width or bounds[3] == alpha.height:
        raise AssertionError(f"{relative}: visible artwork requires a transparent margin")
    return hashlib.sha256(alpha.crop(bounds).resize((96, 96)).tobytes()).hexdigest()


class AlternateEmblems(unittest.TestCase):
    def test_every_native_dlc_and_custom_civ_has_four_distinct_alternates_and_a_fifth_primary(self):
        catalog = json.loads((ROOT / "tools" / "official-icon-catalog.json").read_text(encoding="utf-8"))
        primaries = {entry["key"].removeprefix("CIVILIZATION_"): entry["art"]
                     for entry in catalog["entries"]
                     if entry["category"] == "civ" and entry["key"] != "CIVILIZATION_RANDOM"}
        official = registry("OFFICIAL_CIV_EMBLEM_CHOICES")
        self.assertEqual(set(official), set(primaries))
        custom = registry("CUSTOM_CIV_EMBLEM_CHOICES")
        content = json.loads((ROOT / "tools" / "civilizations.json").read_text(encoding="utf-8"))
        for era in ("antiquity", "exploration", "modern"):
            content += json.loads((ROOT / "tools" / f"civilizations-{era}-additions.json").read_text(encoding="utf-8"))
        self.assertEqual(set(custom), {"ANTHRO_" + civ["key"] for civ in content})
        primaries.update({"ANTHRO_" + civ["key"]: f"art/civilizations/{civ['key'].lower()}.png" for civ in content})
        for civ, choices in {**official, **custom}.items():
            with self.subTest(civ=civ):
                self.assertEqual(len(choices), 4)
                hashes = {silhouette(primaries[civ])}
                for choice in choices:
                    self.assertTrue(choice["name"])
                    self.assertTrue(choice["texture"].startswith(PREFIX))
                    digest = silhouette(choice["texture"].removeprefix(PREFIX))
                    self.assertNotIn(digest, hashes, "same-culture neighbors need genuinely different silhouettes")
                    hashes.add(digest)
                self.assertEqual(len(hashes), 5)

    def test_raster_assets_are_mounted_in_both_shell_and_game(self):
        mounted = {"shell": set(), "game": set()}
        for group in ET.parse(MOD / "anthroprocenia.modinfo").getroot().iter():
            if group.tag.rsplit("}", 1)[-1] != "ActionGroup" or group.get("scope") not in mounted:
                continue
            for action in group.iter():
                if action.tag.rsplit("}", 1)[-1] == "ImportFiles":
                    mounted[group.get("scope")].update(item.text for item in action)
        for choices in {**registry("OFFICIAL_CIV_EMBLEM_CHOICES"), **registry("CUSTOM_CIV_EMBLEM_CHOICES")}.values():
            for choice in choices:
                relative = choice["texture"].removeprefix(PREFIX)
                for scope in mounted:
                    self.assertIn(relative, mounted[scope], f"{scope}: {relative}")


if __name__ == "__main__":
    unittest.main()
