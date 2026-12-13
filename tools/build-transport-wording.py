"""Generate language-qualified UI terminology overrides without changing gameplay identifiers."""
import argparse
import importlib
from pathlib import Path
import re
import xml.etree.ElementTree as ET

native = importlib.import_module("progression-native")
OUTPUT = native.MOD / "text" / "en_us" / "TransportUnits.xml"
WORD = re.compile(r"\bcommander(s?)\b", re.IGNORECASE)


def transport_wording(text):
    return "".join(part if index % 2 else WORD.sub(
        lambda match: "Transport Units" if match[1] else "Transport Unit", part)
        for index, part in enumerate(re.split(r"(\[[^\]]+\]|\{[^}]+\})", text)))


def generate(base=native.DEFAULT_BASE):
    texts = {}
    paths = sorted(base.glob("modules/**/text/en_us/*.xml"))
    paths += sorted((base.parent / "DLC").glob("**/text/en_us/*.xml"))
    paths += sorted((native.MOD / "text" / "en_us").glob("*.xml"))
    for path in paths:
        if path == OUTPUT:
            continue
        root = ET.parse(path).getroot()
        for table in root:
            if table.tag not in ("EnglishText", "LocalizedText"):
                continue
            for row in table:
                tag = row.get("Tag")
                language = row.get("Language", "en_US")
                text = row.findtext("Text")
                if tag and language == "en_US" and text:
                    texts[tag] = text
    root = ET.Element("Database")
    table = ET.SubElement(root, "LocalizedText")
    for tag, text in sorted(texts.items()):
        changed = transport_wording(text)
        if changed != text:
            row = ET.SubElement(table, "Replace", Language="en_US", Tag=tag)
            ET.SubElement(row, "Text").text = changed
    ET.indent(root, space="  ")
    return '<?xml version="1.0" encoding="utf-8"?>\n' + ET.tostring(root, encoding="unicode") + "\n"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", type=Path, default=native.DEFAULT_BASE)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    result = generate(args.base)
    if args.check:
        if not OUTPUT.is_file() or OUTPUT.read_text(encoding="utf-8") != result:
            raise SystemExit("Transport Unit localization must be regenerated.")
    else:
        OUTPUT.write_text(result, encoding="utf-8", newline="\n")
        print(f"Wrote {OUTPUT}")
