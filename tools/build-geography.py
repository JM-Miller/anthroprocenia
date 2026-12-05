"""Compile the editable geography XML into the shared native/editor module."""
import argparse
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "anthroprocenia" / "data" / "geography-hierarchy.xml"
TARGET = ROOT / "anthroprocenia" / "maps" / "colossal-earth" / "anthro-colossal-earth-geography-data.js"
LEVELS = {"continent": "world", "subcontinent": "continent", "region": "subcontinent", "subregion": "region"}
FEATURES = {"island", "archipelago", "ocean", "sea", "gulf", "lake", "river", "mountains"}


def compile_geography(source=SOURCE):
    root = ET.parse(source).getroot()
    if root.tag != "Geography":
        raise ValueError("Expected Geography root.")
    width, height = int(root.attrib["width"]), int(root.attrib["height"])
    if width <= 0 or height <= 0:
        raise ValueError("Geography dimensions must be positive.")
    areas, identities = [], []
    ids = {}
    coverage = set()
    for element in root:
        if element.tag == "CountryIdentity":
            allowed = {"id", "civilizations", "island", "majorityLand", "mainlandContinent", "name", "adjective", "people"}
            rule = dict(element.attrib)
            if set(rule) - allowed or any(not rule.get(key) for key in
                                          ("id", "civilizations", "island", "name", "adjective", "people")):
                raise ValueError(f"Invalid country identity {rule}.")
            if rule.get("majorityLand", "false") not in {"true", "false"}:
                raise ValueError(f"Invalid majorityLand in {rule['id']}.")
            rule["civilizations"] = rule["civilizations"].split("|")
            rule["majorityLand"] = rule.get("majorityLand") == "true"
            if any(previous["id"] == rule["id"] for previous in identities):
                raise ValueError(f"Duplicate country identity {rule['id']}.")
            identities.append(rule)
            continue
        if element.tag != "Area":
            raise ValueError(f"Unknown geography element {element.tag}.")
        allowed = {"id", "kind", "name", "parent", "tiles", "aliases"}
        if set(element.attrib) - allowed:
            raise ValueError(f"Unknown attributes in {element.attrib}.")
        area = dict(element.attrib)
        if not area.get("id") or not area.get("name") or area.get("kind") not in {*LEVELS, *FEATURES, "world"}:
            raise ValueError(f"Invalid geography area {area}.")
        if area["id"] in ids:
            raise ValueError(f"Duplicate geography ID {area['id']}.")
        if "aliases" in area:
            area["aliases"] = [value.strip() for value in area["aliases"].split("|") if value.strip()]
        ids[area["id"]] = area
        areas.append(area)
    for area in areas:
        parent = ids.get(area.get("parent"))
        kind = area["kind"]
        if kind in LEVELS and (not parent or parent["kind"] != LEVELS[kind]):
            raise ValueError(f"Invalid {kind} parent for {area['id']}.")
        if kind in FEATURES and not parent:
            raise ValueError(f"Missing feature parent for {area['id']}.")
        visited = set()
        cursor = area
        while cursor:
            if cursor["id"] in visited:
                raise ValueError(f"Cycle at {area['id']}.")
            visited.add(cursor["id"])
            cursor = ids.get(cursor.get("parent"))
        seen = set()
        for token in area.get("tiles", "").split(","):
            if not token:
                continue
            bounds = token.split("-")
            first, last = int(bounds[0]), int(bounds[-1])
            if len(bounds) > 2 or not 0 <= first <= last < width * height:
                raise ValueError(f"Invalid tile range {token} in {area['id']}.")
            for tile in range(first, last + 1):
                if tile in seen or kind == "subregion" and tile in coverage:
                    raise ValueError(f"Overlapping tile {tile} in {area['id']}.")
                seen.add(tile)
        if kind == "subregion":
            coverage.update(seen)
    if len(coverage) != width * height:
        raise ValueError(f"Subregions cover {len(coverage)} of {width * height} tiles.")
    for rule in identities:
        if ids.get(rule["island"], {}).get("kind") != "island":
            raise ValueError(f"Missing island in {rule['id']}.")
        if rule.get("mainlandContinent") and ids.get(rule["mainlandContinent"], {}).get("kind") != "continent":
            raise ValueError(f"Missing mainland continent in {rule['id']}.")
    return {"width": width, "height": height, "sourceHash": hashlib.sha256(Path(source).read_bytes()).hexdigest(),
            "areas": areas, "countryIdentities": identities}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Reject stale generated geography without rewriting it.")
    args = parser.parse_args()
    data = compile_geography()
    contents = "// Generated by tools/build-geography.py from data/geography-hierarchy.xml.\n"
    contents += "export const geographyDefinition = " + json.dumps(data, ensure_ascii=True, separators=(",", ":")) + ";\n"
    if args.check:
        if TARGET.read_text(encoding="utf-8") != contents:
            raise ValueError("Generated geography is stale. Run python tools\\build-geography.py.")
    else:
        TARGET.write_text(contents, encoding="utf-8", newline="\n")
    print(f"Compiled {len(data['areas'])} geographic areas; {data['width'] * data['height']} exact tiles.")


if __name__ == "__main__":
    main()
