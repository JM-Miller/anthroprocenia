"""Import original engraved kit symbols and painted scenes; never draw placeholders."""
import argparse
import importlib.util
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "anthroprocenia" / "art" / "civilizations"
KEYS = ("GAELS", "ATHABASKANS", "IRELAND")
spec = importlib.util.spec_from_file_location("art_import", ROOT / "tools" / "import-requested-civilization-art.py")
art = importlib.util.module_from_spec(spec)
spec.loader.exec_module(art)


def generate(args):
    keys = getattr(args, "keys", KEYS)
    cells = art.cells(args.art_atlas, len(keys), 7, grey_backdrop=True)
    with Image.open(args.scene_atlas) as source:
        scenes = source.convert("RGB")
    cuts = [0, *args.scene_cuts, scenes.height]
    if len(cuts) != len(keys) + 1 or any(a >= b for a, b in zip(cuts, cuts[1:])):
        raise ValueError("Scene cuts must provide one increasing interior pixel row between each kit.")
    outputs = {}
    for column, key in enumerate(keys):
        outputs[ART / f"{key.lower()}.png"] = art.rgba(cells[0, column])
        outputs[ART / "scenes" / f"scene_anthro_{key.lower()}.png"] = scenes.crop(
            (0, cuts[column], scenes.width, cuts[column + 1]))
        military_tiers = 2 if key == "ATHABASKANS" else 3
        masks = {
            f"building_anthro_{key}_1": cells[1, column],
            f"building_anthro_{key}_2": cells[2, column],
            f"quarter_anthro_{key}": cells[3, column],
            f"improvement_anthro_{key}": cells[4, column],
            f"unit_anthro_{key}_{military_tiers + 1}": cells[6, column],
        }
        for tier in range(1, military_tiers + 1):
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
    print(f"Imported {len(outputs)} original engraved symbols and painted scenes.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--keys", nargs="+", default=KEYS, help="Civilization keys in atlas column order.")
    parser.add_argument("--art-atlas", type=Path, required=True, help="Three columns by seven rows, Gaels/Dene/Ireland.")
    parser.add_argument("--scene-atlas", type=Path, required=True, help="Three painted scenes stacked in kit order.")
    parser.add_argument("--scene-cuts", type=int, nargs="+", required=True, help="Pixel rows separating the painted scenes.")
    generate(parser.parse_args())
