"""Preserve curated seats and expand each kit to exactly 64 distinct names."""
from pathlib import Path
import argparse
import unicodedata
import xml.etree.ElementTree as ET

COUNT = 64
PREFIXES = (
    "Upper", "Lower", "New", "Old", "High", "Little", "Greater", "River",
    "Hill", "Coastal", "Eastern", "Western", "Northern", "Southern",
    "Forest", "Lake", "Valley", "Stone", "Spring", "Meadow",
    "Green", "Red", "White", "Southbank", "Northbank", "Eastbank", "Westbank",
)
MARKER = " Fictional regional offshoots of attested toponyms; not historical attestations. "

# Reviewed, distinct places from the original mod's local civilization name pools.
# Regional reconstructions, geographic labels, and aliases of existing towns are excluded.
# These inherit the period/site caveats in SETTLEMENT_NAME_SOURCES.txt.
SOURCE_ADDITIONS = {
    "e0-caralans": ("Chupacigarro", "Allpacoto"),
    "e1-gaels": ("Clogher", "Dunadd"),
    "e1-nordic": ("Hodde", "Grontoft", "Uppakra", "Gudme"),
    "e2-eire": ("Kells", "Derry", "Dublin", "Cork", "Kilkenny", "Galway"),
    "e2-belgae": ("Bibrax", "Pommiers", "Titelberg", "Gournay", "Saint-Maur"),
    "e3-picts": ("Tap o' Noth", "Dunnicaer"),
    "e4-javanese": ("Dieng", "Prambanan", "Mantyasih", "Wwatan"),
    "e4-rus": ("Suzdal",),
    "e4-franks": ("Worms",),
    "e4-lombards": ("Salerno",),
    "e4-papacy": ("Bologna", "Ravenna", "Ancona"),
    "e5-pueblo": ("Jemez", "Cochiti", "Ohkay Owingeh"),
    "e5-innu": ("Mani-utenam", "Essipit", "Nutashkuan"),
    "e5-ayutthaya": ("Sukhothai", "Mergui"),
    "e5-timurids": ("Kabul",),
    "e6-apache": ("Ojo Caliente", "Bylas", "Camp Verde"),
    "e6-inuit": ("Iqaluit", "Pangnirtung", "Igloolik", "Kinngait", "Arviat",
                 "Kugluktuk", "Naujaat", "Ulukhaktok"),
    "e6-dutch": ("Haarlem", "Hoorn", "Enkhuizen"),
}


def name_key(name: str) -> str:
    return "".join(c for c in unicodedata.normalize("NFD", name)
                   if c.isalnum()).upper()


def expand(path: Path, check_only: bool) -> None:
    parser = ET.XMLParser(target=ET.TreeBuilder(insert_comments=True))
    tree = ET.parse(path, parser=parser)
    lists = tree.getroot().findall("List")
    if len(lists) != 252:
        raise ValueError(f"Expected 252 era-qualified lists, found {len(lists)}")
    expected = {c.attrib["Id"] for c in
                ET.parse(path.with_name("Civilizations.xml")).getroot().iter("Civilization")}
    actual = [row.attrib["CivilizationId"] for row in lists]
    if set(actual) != expected or len(set(actual)) != len(actual):
        raise ValueError("Settlement list IDs must match the unchanged civilization catalog")
    changed = False
    for row in lists:
        names = [item.text for item in row.findall("Name")]
        if any(not name or name != name.strip() or len(name) > 64 for name in names):
            raise ValueError(f"Invalid name in {row.attrib['CivilizationId']}")
        used = {name_key(name) for name in names}
        if len(used) != len(names):
            raise ValueError(f"Duplicate name in {row.attrib['CivilizationId']}")
        if len(names) > COUNT:
            raise ValueError(f"{row.attrib['CivilizationId']} has more than {COUNT} names")
        additions = [n for n in SOURCE_ADDITIONS.get(row.attrib["CivilizationId"], ())
                     if name_key(n) not in used]
        if len(names) == COUNT and not additions:
            continue
        if check_only:
            raise ValueError(f"{row.attrib['CivilizationId']} needs regeneration ({len(names)} names)")
        if len(names) + len(additions) > COUNT:
            raise ValueError(f"No room for source additions in {row.attrib['CivilizationId']}")
        children = list(row)
        marker = next((c for c in children if c.tag is ET.Comment and c.text == MARKER), None)
        originals = tuple(c.text for c in children[:children.index(marker)]
                          if c.tag == "Name") if marker is not None else tuple(names)
        insert_at = children.index(marker) if marker is not None else len(children)
        for name in additions:
            element = ET.Element("Name")
            element.text = name
            row.insert(insert_at, element)
            insert_at += 1
            names.append(name)
            used.add(name_key(name))
        originals += tuple(additions)
        if marker is None:
            row.append(ET.Comment(MARKER))
        for prefix in PREFIXES:
            for base in originals:
                candidate = f"{prefix} {base}"
                if len(names) == COUNT:
                    break
                if len(candidate) <= 64 and name_key(candidate) not in used:
                    ET.SubElement(row, "Name").text = candidate
                    used.add(name_key(candidate))
                    names.append(candidate)
            if len(names) == COUNT:
                break
        if len(names) != COUNT:
            raise ValueError(f"Could not expand {row.attrib['CivilizationId']}")
        changed = True
    if changed:
        ET.indent(tree, space="  ")
        path.write_bytes(ET.tostring(tree.getroot(), encoding="utf-8", xml_declaration=True) + b"\n")
    historical = sum(next((i for i, c in enumerate(row) if c.tag is ET.Comment),
                          len(row)) for row in lists)
    total = sum(len(row.findall("Name")) for row in lists)
    print(f"{len(lists)} lists verified; exactly {COUNT} each; {total} names "
          f"({historical} curated historical/site labels, {total - historical} fictional offshoots).")


if __name__ == "__main__":
    arguments = argparse.ArgumentParser()
    arguments.add_argument("--check", action="store_true")
    options = arguments.parse_args()
    expand(Path(__file__).resolve().parents[1] / "src" / "Anthro.Core" / "Data" / "SettlementNames.xml", options.check)
