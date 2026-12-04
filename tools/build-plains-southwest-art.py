"""Import original Lakhota/Navajo engraved artwork without changing scene art."""
import argparse
import importlib.util
from pathlib import Path
from PIL import ImageDraw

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


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--art-atlas", type=Path, required=True, help="Original two-column, seven-row engraved art atlas.")
    generate(parser.parse_args().art_atlas)
