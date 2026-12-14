"""Prepare engraving masks and derive application icons from the menu compass."""
from pathlib import Path
import argparse
import struct
from PIL import Image, ImageChops, ImageOps

parser = argparse.ArgumentParser()
parser.add_argument("atlas", type=Path, nargs="?",
                    help="Rebuild masks first; omit to rebuild only application icons.")
args = parser.parse_args()
target = Path(__file__).resolve().parents[1] / "src" / "Anthro.Client.Xna" / "Assets" / "Icons"
target.mkdir(parents=True, exist_ok=True)
names = [
    "guard", "founder", "granary", "market",
    "seeds", "stonework", "writing", "council",
    "aurelian", "verdant", "leader-aurelian", "leader-verdant",
    "gold", "chronicle", "diplomacy", "world",
]
if args.atlas is not None:
    image = Image.open(args.atlas).convert("RGB")
    for index, name in enumerate(names):
        column, row = index % 4, index // 4
        bounds = (round(column * image.width / 4), round(row * image.height / 4),
                  round((column + 1) * image.width / 4), round((row + 1) * image.height / 4))
        cell = image.crop(bounds)
        channels = cell.split()
        alpha = ImageChops.lighter(ImageChops.lighter(channels[0], channels[1]), channels[2])
        alpha = ImageOps.autocontrast(alpha, cutoff=1)
        box = alpha.point(lambda value: 255 if value > 32 else 0).getbbox()
        if box is None:
            raise ValueError(f"Empty engraving: {name}")
        mask = alpha.crop(box)
        mask.thumbnail((224, 224), Image.Resampling.LANCZOS)
        result = Image.new("RGBA", (256, 256), (255, 255, 255, 0))
        result.paste(Image.new("RGBA", mask.size, (255, 255, 255, 255)),
                     ((256 - mask.width) // 2, (256 - mask.height) // 2))
        padded = Image.new("L", (256, 256), 0)
        padded.paste(mask, ((256 - mask.width) // 2, (256 - mask.height) // 2))
        result.putalpha(padded)
        result.save(target / f"{name}.png")
    print(f"Prepared {len(names)} original engraving masks in {target}")

with Image.open(target / "world.png") as compass:
    mask = compass.convert("RGBA").getchannel("A")
icon = Image.new("RGBA", mask.size, (0, 0, 0, 0))
engraving = Image.new("RGBA", mask.size, (242, 222, 181, 255))
engraving.putalpha(mask)
icon.alpha_composite(engraving)
icon.save(target / "compass.ico", sizes=[(n, n) for n in (16, 24, 32, 48, 64, 128, 256)])
pixels = icon.transpose(Image.Transpose.FLIP_TOP_BOTTOM).tobytes("raw", "BGRA")
# SDL needs explicit alpha bitfields; ordinary RGB BMP output discards transparency.
header = struct.pack("<IiiHHIIiiII", 108, icon.width, icon.height, 1, 32, 3,
                     len(pixels), 3780, 3780, 0, 0)
header += struct.pack("<IIIII", 0x00FF0000, 0x0000FF00, 0x000000FF, 0xFF000000, 0x73524742)
header += bytes(48)
file_header = struct.pack("<2sIHHI", b"BM", 14 + len(header) + len(pixels), 0, 0, 14 + len(header))
(target / "compass.bmp").write_bytes(file_header + header + pixels)
print(f"Prepared Windows executable and SDL window compass icons in {target}")
