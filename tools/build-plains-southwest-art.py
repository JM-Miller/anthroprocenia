"""Import original Plains and Southwest civilization artwork atlases."""
import argparse
import importlib.util
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "anthroprocenia" / "art" / "civilizations"
spec = importlib.util.spec_from_file_location("art_import", ROOT / "tools" / "import-requested-civilization-art.py")
art = importlib.util.module_from_spec(spec)
spec.loader.exec_module(art)


def generate(atlas):
    cells = art.cells(atlas, 2, 7, grey_backdrop=True)
    outputs = {}
    for column, key in enumerate(("LAKHOTA", "NAVAJO")):
        outputs[ART / f"{key.lower()}.png"] = art.rgba(cells[0, column])
        masks = {
            f"building_anthro_{key}_1": cells[1, column],
            f"building_anthro_{key}_2": cells[2, column],
            f"quarter_anthro_{key}": cells[3, column],
            f"improvement_anthro_{key}": cells[4, column],
            f"unit_anthro_{key}_4": cells[6, column],
        }
        for tier in range(1, 4):
            mask = cells[5, column].copy()
            if tier > 1:
                draw = ImageDraw.Draw(mask)
                for rank in range(tier):
                    x = 225 + rank * 25
                    draw.line(((x, 487), (x + 10, 477), (x + 20, 487)), fill=255, width=4)
            masks[f"unit_anthro_{key}_{tier}"] = mask
        for name, mask in masks.items():
            outputs[ART / "icons" / f"{name.lower()}.png"] = art.rgba(mask)
    for path, image in outputs.items():
        path.parent.mkdir(parents=True, exist_ok=True)
        image.save(path)
    print(f"Imported {len(outputs)} original engraved icons; existing Lakhota/Navajo scenes preserved.")

def generate_southwest(icons, scenes):
    cells = art.cells(icons, 3, 7, grey_backdrop=True)
    outputs = {}
    with Image.open(scenes) as source:
        paintings = source.convert("RGB")
    for column, key in enumerate(("OSHARA", "PUEBLO", "APACHE")):
        tiers = 2 if key == "OSHARA" else 3
        outputs[ART / f"{key.lower()}.png"] = art.rgba(cells[0, column])
        outputs[ART / "scenes" / f"scene_anthro_{key.lower()}.png"] = paintings.crop((
            0, round(column * paintings.height / 3), paintings.width, round((column + 1) * paintings.height / 3)))
        masks = {
            f"building_anthro_{key}_1": cells[1, column],
            f"building_anthro_{key}_2": cells[2, column],
            f"quarter_anthro_{key}": cells[3, column],
            f"improvement_anthro_{key}": cells[4, column],
            f"unit_anthro_{key}_{tiers + 1}": cells[6, column],
        }
        for tier in range(1, tiers + 1):
            mask = cells[5, column].copy()
            if tier > 1:
                draw = ImageDraw.Draw(mask)
                for rank in range(tier):
                    x = 225 + rank * 25
                    draw.line(((x, 487), (x + 10, 477), (x + 20, 487)), fill=255, width=4)
            masks[f"unit_anthro_{key}_{tier}"] = mask
        for name, mask in masks.items():
            outputs[ART / "icons" / f"{name.lower()}.png"] = art.rgba(mask)
    for path, image in outputs.items():
        path.parent.mkdir(parents=True, exist_ok=True)
        image.save(path)
    print(f"Imported {len(outputs)} original Oshara, Pueblo and Apache artwork files.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--art-atlas", type=Path, help="Original Lakhota/Navajo two-column, seven-row engraved art atlas.")
    parser.add_argument("--southwest-icons", type=Path, help="Original Oshara/Pueblo/Apache three-column, seven-row icon atlas.")
    parser.add_argument("--southwest-scenes", type=Path, help="Original Oshara/Pueblo/Apache three-row painted scene atlas.")
    args = parser.parse_args()
    if bool(args.southwest_icons) != bool(args.southwest_scenes):
        parser.error("--southwest-icons and --southwest-scenes must be supplied together.")
    if not args.art_atlas and not args.southwest_icons:
        parser.error("Supply --art-atlas or both Southwest atlases.")
    if args.art_atlas:
        generate(args.art_atlas)
    if args.southwest_icons:
        generate_southwest(args.southwest_icons, args.southwest_scenes)
