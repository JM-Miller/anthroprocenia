"""Import the original seven-civilization scene and engraved artwork atlases."""
import argparse
import json
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageStat

ROOT = Path(__file__).resolve().parents[1] / "anthroprocenia" / "art" / "civilizations"
KEYS = ("NAHUATL", "ALGONQUIN", "INNU", "PURUPECHA", "INUIT", "GUATEMALA", "HAIDA")


def foreground(path, grey_backdrop=False):
    with Image.open(path) as source:
        image = source.convert("RGBA")
    light = image.convert("L")
    if grey_backdrop:
        light = light.point([max(0, min(255, (value - 195) * 255 // 45)) for value in range(256)])
    alpha = ImageChops.multiply(light, image.getchannel("A"))
    return alpha.point([value if value >= 24 else 0 for value in range(256)])


def cuts(mask, count, vertical=False):
    length = mask.height if vertical else mask.width
    projection = []
    for index in range(length):
        box = (0, index, mask.width, index + 1) if vertical else (index, 0, index + 1, mask.height)
        projection.append(ImageStat.Stat(mask.crop(box)).sum[0])
    result = [0]
    for number in range(1, count):
        target = number * length / count
        start = max(result[-1] + 1, round(target - length / count * 0.35))
        end = min(length - 1, round(target + length / count * 0.35))
        gap = min(range(start, end), key=lambda index: (
            sum(projection[max(0, index - 2):index + 3]), abs(index - target)))
        if projection[gap]:
            raise ValueError(f"No empty artwork boundary near cell {number}/{count}; inspect the atlas.")
        result.append(gap)
    return result + [length]


def normalized(mask):
    bounds = mask.getbbox()
    if not bounds:
        raise ValueError("An artwork cell has no visible foreground.")
    content = mask.crop(bounds)
    scale = 448 / max(content.size)
    content = content.resize((max(1, round(content.width * scale)), max(1, round(content.height * scale))),
                             Image.Resampling.LANCZOS)
    alpha = Image.new("L", (512, 512))
    alpha.paste(content, ((512 - content.width) // 2, (512 - content.height) // 2))
    if sum(alpha.histogram()[32:]) < 1000:
        raise ValueError("An artwork cell has insufficient visible detail.")
    return alpha


def cells(path, columns, rows, grey_backdrop=False):
    mask = foreground(path, grey_backdrop)
    horizontal = cuts(mask, columns)
    result = {}
    for column in range(columns):
        strip = mask.crop((horizontal[column], 0, horizontal[column + 1], mask.height))
        vertical = cuts(strip, rows, vertical=True)
        for row in range(rows):
            result[row, column] = normalized(strip.crop((0, vertical[row], strip.width, vertical[row + 1])))
    return result


def rgba(alpha):
    image = Image.new("RGBA", alpha.size, (255, 255, 255, 0))
    image.putalpha(alpha)
    return image


def quarter(first, second):
    alpha = Image.new("L", (512, 512))
    for image, x in ((first, 12), (second, 258)):
        content = image.crop(image.getbbox())
        content.thumbnail((242, 350), Image.Resampling.LANCZOS)
        layer = Image.new("L", alpha.size)
        layer.paste(content, (x + (242 - content.width) // 2, 400 - content.height))
        alpha = ImageChops.lighter(alpha, layer)
    return normalized(alpha)


def generate(args):
    metadata = {civ["key"]: civ for era in ("antiquity", "exploration", "modern")
                for civ in json.loads((ROOT.parents[2] / "tools" / f"civilizations-{era}-additions.json")
                                      .read_text(encoding="utf-8"))}
    emblems = cells(args.emblems, 2, 4, grey_backdrop=True)
    buildings = cells(args.constructibles, 3, 7, grey_backdrop=True)
    guatemala = cells(args.guatemala, 3, 1)
    units = cells(args.units, 2, 7)
    with Image.open(args.scenes) as source:
        scenes = source.convert("RGB")
    outputs = {}
    for index, key in enumerate(KEYS):
        row, column = divmod(index, 2)
        outputs[ROOT / f"{key.lower()}.png"] = rgba(emblems[row, column])
        outputs[ROOT / "scenes" / f"scene_anthro_{key.lower()}.png"] = scenes.crop((
            round(column * scenes.width / 2), round(row * scenes.height / 4),
            round((column + 1) * scenes.width / 2), round((row + 1) * scenes.height / 4)))
        first, second = (guatemala[0, 0], guatemala[0, 1]) if key == "GUATEMALA" else (
            buildings[index, 0], buildings[index, 1])
        icons = {
            f"building_anthro_{key}_1": first,
            f"building_anthro_{key}_2": second,
            f"quarter_anthro_{key}": guatemala[0, 2] if key == "GUATEMALA" else quarter(first, second),
            f"improvement_anthro_{key}": buildings[index, 2],
            f"unit_anthro_{key}_{len(metadata[key]['donors']) + 1}": units[index, 1],
        }
        for tier in range(1, len(metadata[key]["donors"]) + 1):
            alpha = units[index, 0].copy()
            if tier > 1:
                draw = ImageDraw.Draw(alpha)
                for rank in range(tier):
                    x = 225 + rank * 25
                    draw.line(((x, 487), (x + 10, 477), (x + 20, 487)), fill=255, width=4)
            icons[f"unit_anthro_{key}_{tier}"] = alpha
        for name, alpha in icons.items():
            outputs[ROOT / "icons" / f"{name.lower()}.png"] = rgba(alpha)
    for path, image in outputs.items():
        path.parent.mkdir(parents=True, exist_ok=True)
        image.save(path)
    print(f"Imported {len(outputs)} original artwork files for {len(KEYS)} civilizations.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("scenes", "emblems", "constructibles", "guatemala", "units"):
        parser.add_argument("--" + name, type=Path, required=True)
    generate(parser.parse_args())
