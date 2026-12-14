"""Rebuild civilization scenes/emblems from original art and recorded contact sheets."""
import argparse
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET

from PIL import Image, ImageChops, ImageOps

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "art-source" / "civilizations"
TARGET = ROOT / "src" / "Anthro.Client.Xna" / "Assets" / "Civilizations"
ORIGINAL = ROOT.parent / "anthroprocenia" / "art" / "civilizations"
ALIASES = {
    "e0-caralans": "caralans", "e0-scythians": "scythia",
    "e1-nahuas": "nahuatl", "e1-gaels": "gaels", "e1-nordic": "nordic",
    "e1-thracians": "thrace", "e1-iberians": "iberia", "e1-phoenecians": "tyre",
    "e2-athabaskans": "athabaskans", "e2-suebi": "suebi", "e2-belgae": "belgae",
    "e3-algonquians": "algonquin", "e3-britons": "britons", "e3-picts": "pictish",
    "e4-taino": "taino", "e4-dine": "navajo", "e4-lakota": "lakhota",
    "e4-javanese": "javanese", "e4-rus": "rus", "e4-franks": "franks",
    "e4-lombards": "lombards", "e4-papacy": "papal_states",
    "e4-byzantines": "byzantium", "e4-zimbabweans": "zimbabwe",
    "e5-aztecs": "aztec", "e5-pueblo": "pueblo", "e5-kainenkehaka": "mohawk",
    "e5-innu": "innu", "e5-ayutthaya": "ayutthaya", "e5-timurids": "timurids",
    "e5-irish": "ireland", "e5-scottish": "scotland", "e5-venitians": "venice",
    "e6-apache": "apache", "e6-inuit": "inuit", "e6-dutch": "dutch",
    "e6-tuscans": "florence", "e6-portuguese": "portugal",
    "e7-gran-columbians": "gran_colombia", "e7-brazillians": "brazil",
    "e7-belgians": "belgium", "e8-haitians": "haiti", "e8-dominicans": "dominican",
    "e8-indonesians": "indonesia", "e8-kazakstanis": "kazakh",
    "e8-afghanistanis": "afghanistan", "e8-arab-egpytians": "wafdist_egypt",
}


def kits():
    return [c.attrib["Id"] for c in ET.parse(
        ROOT / "src" / "Anthro.Core" / "Data" / "Civilizations.xml"
    ).getroot().iter("Civilization")]


def engraving(image):
    if image.mode == "RGBA" and image.getchannel("A").getextrema()[0] == 0:
        alpha = image.getchannel("A")
    else:
        channels = image.convert("RGB").split()
        alpha = ImageChops.lighter(ImageChops.lighter(channels[0], channels[1]), channels[2])
        alpha = ImageOps.autocontrast(alpha, cutoff=1)
        alpha = alpha.point(lambda value: 0 if value < 24 else value)
    box = alpha.point(lambda value: 255 if value > 48 else 0).getbbox()
    if box is None:
        raise ValueError("Empty engraving")
    alpha = alpha.crop(box)
    alpha.thumbnail((172, 172), Image.Resampling.LANCZOS)
    padded = Image.new("L", (192, 192), 0)
    padded.paste(alpha, ((192 - alpha.width) // 2, (192 - alpha.height) // 2))
    result = Image.new("RGBA", (192, 192), (255, 255, 255, 0))
    result.putalpha(padded)
    return result


def save_scene(image, civ):
    image = image.convert("RGB")
    image = ImageOps.fit(image, (640, 360), Image.Resampling.LANCZOS)
    image.save(TARGET / "Scenes" / f"{civ}.png", optimize=True)


def rebuild():
    for folder in ("Icons", "Scenes"):
        (TARGET / folder).mkdir(parents=True, exist_ok=True)
    ids = kits()
    if len(set(ALIASES.values())) != len(ALIASES):
        raise ValueError("Original artwork cannot be reused for two era-qualified kits")
    for civ, slug in ALIASES.items():
        with Image.open(ORIGINAL / f"{slug}.png") as image:
            engraving(image).save(TARGET / "Icons" / f"{civ}.png", optimize=True)
        with Image.open(ORIGINAL / "scenes" / f"scene_anthro_{slug}.png") as image:
            save_scene(image, civ)
    records = json.loads((SOURCE / "sheets.json").read_text(encoding="utf-8"))
    seen = set(ALIASES)
    for record in records:
        with Image.open(SOURCE / record["File"]) as image:
            for index, civ in enumerate(record["Ids"]):
                if civ is None:
                    continue
                if civ not in ids or civ in seen:
                    raise ValueError(f"Unknown or duplicate source civilization: {civ}")
                seen.add(civ)
                column, row = index % 2, index // 2
                cell = image.crop((round(column * image.width / 2),
                                   round(row * image.height / 2),
                                   round((column + 1) * image.width / 2),
                                   round((row + 1) * image.height / 2)))
                fraction = record.get("SceneFraction")
                if isinstance(fraction, list):
                    fraction = fraction[index]
                if fraction is None:
                    gray = cell.convert("L")
                    left, right = round(cell.width * 0.08), round(cell.width * 0.92)
                    split = next((y for y in range(round(cell.height * 0.55),
                                                  round(cell.height * 0.85))
                                  if sum(gray.crop(
                                      (left, y, right, y + 3)).histogram()[:24])
                                  > (right - left) * 3 * 0.84), None)
                    if split is None:
                        raise ValueError(f"Cannot locate scene/engraving boundary: {civ}")
                else:
                    split = round(cell.height * fraction)
                save_scene(cell.crop((0, 0, cell.width, split)), civ)
                inset = round(cell.width * 0.065)
                band = cell.crop((inset, split + 3, cell.width - inset,
                                  cell.height - round(cell.height * 0.025)))
                engraving(band).save(TARGET / "Icons" / f"{civ}.png", optimize=True)
    catalog = {"Civilizations": [
        {"Id": civ, "Icon": f"Icons\\{civ}.png", "Scene": f"Scenes\\{civ}.png"}
        for civ in ids
    ]}
    (TARGET / "catalog.json").write_text(
        json.dumps(catalog, indent=2) + "\n", encoding="utf-8"
    )
    missing = [civ for civ in ids if civ not in seen]
    print(json.dumps({"Reused": len(ALIASES), "Generated": len(seen) - len(ALIASES),
                      "Missing": missing}, indent=2))
    return missing


def validate():
    ids = kits()
    catalog = json.loads((TARGET / "catalog.json").read_text(encoding="utf-8"))["Civilizations"]
    if [c["Id"] for c in catalog] != ids or len(set(ids)) != len(ids):
        raise ValueError("Catalog must match every XML ID exactly once")
    hashes = {}
    painting_hashes = set()
    missing = []
    for entry in catalog:
        for kind in ("Icon", "Scene"):
            path = TARGET.joinpath(*entry[kind].split("\\"))
            if not path.is_file():
                missing.append(entry["Id"] + ":" + kind)
                continue
            with Image.open(path) as image:
                image.load()
                if kind == "Icon":
                    if image.mode != "RGBA" or image.getchannel("A").getextrema() != (0, 255):
                        raise ValueError(f"Invalid icon alpha: {path}")
                    visible = sum(image.getchannel("A").histogram()[49:])
                    if visible < 192 * 192 * 0.005:
                        raise ValueError(f"Engraving has too few visible pixels: {path}")
                    digest = hashlib.sha256(path.read_bytes()).hexdigest()
                    if digest in hashes:
                        raise ValueError(f"Duplicate icon: {entry['Id']} and {hashes[digest]}")
                    hashes[digest] = entry["Id"]
                else:
                    gray = image.convert("L")
                    if image.size != (640, 360) or gray.getextrema()[1] < 32:
                        raise ValueError(f"Invalid painting: {path}")
                    if sum(gray.crop((0, 330, 640, 360)).histogram()[:24]) > 640 * 30 * 0.55:
                        raise ValueError(f"Painting crop contains a black emblem band: {path}")
                    digest = hashlib.sha256(image.tobytes()).hexdigest()
                    if digest in painting_hashes:
                        raise ValueError(f"Duplicate painting: {path}")
                    painting_hashes.add(digest)
    if missing:
        raise ValueError("Missing assets: " + ", ".join(missing))
    print(f"Verified {len(ids)} catalog IDs, {len(hashes)} unique RGBA emblems, "
          f"{len(ids)} paintings. Asset bytes: "
          f"{sum(p.stat().st_size for p in TARGET.rglob('*') if p.is_file()):,}. "
          f"Source bytes: {sum(p.stat().st_size for p in SOURCE.rglob('*') if p.is_file()):,}.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--validate", action="store_true")
    parser.add_argument("--missing", action="store_true")
    args = parser.parse_args()
    if args.missing:
        records = json.loads((SOURCE / "sheets.json").read_text(encoding="utf-8"))
        covered = set(ALIASES) | {c for r in records for c in r["Ids"] if c is not None}
        print("\n".join(c for c in kits() if c not in covered))
    elif args.validate:
        validate()
    else:
        if rebuild():
            raise SystemExit("Artwork batch is incomplete; missing IDs are listed above.")
        validate()
