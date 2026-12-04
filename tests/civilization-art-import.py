"""Verify detail preservation, safe atlas cuts, and consistent native icon scale."""
import importlib.util
from pathlib import Path
import tempfile
import unittest
from PIL import Image, ImageDraw

spec = importlib.util.spec_from_file_location(
    "art_import", Path(__file__).resolve().parents[1] / "tools" / "import-requested-civilization-art.py")
art = importlib.util.module_from_spec(spec)
spec.loader.exec_module(art)


class CivilizationArtImport(unittest.TestCase):
    def test_alpha_and_grey_engraving_survive_without_hidden_background_or_black_ink(self):
        image = Image.new("RGBA", (4, 1))
        image.putdata([(120, 120, 120, 255), (255, 255, 255, 0), (0, 0, 0, 255), (255, 255, 255, 128)])
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "engraving.png"
            image.save(path)
            mask = art.foreground(path)
        self.assertEqual([mask.getpixel((x, 0)) for x in range(4)], [120, 0, 0, 128])

    def test_small_units_and_large_emblems_fill_comparable_native_slots(self):
        bounds = []
        for size in [(70, 180), (700, 1800)]:
            mask = art.normalized(Image.new("L", size, 255))
            box = mask.getbbox()
            bounds.append(box)
            self.assertGreater(box[3] - box[1], 430)
            self.assertGreaterEqual(min(box[:2]), 28)
        self.assertEqual(bounds[0], bounds[1])

    def test_unequal_atlas_rows_split_through_empty_space_not_neighboring_artwork(self):
        mask = Image.new("L", (40, 100))
        draw = ImageDraw.Draw(mask)
        draw.rectangle((4, 4, 35, 54), fill=255)
        draw.rectangle((6, 62, 33, 95), fill=255)
        boundary = art.cuts(mask, 2, vertical=True)[1]
        self.assertGreater(boundary, 54)
        self.assertLess(boundary, 62)
        for start, end in zip((0, boundary), (boundary, 100)):
            self.assertIsNotNone(mask.crop((0, start, 40, end)).getbbox())
        with self.assertRaisesRegex(ValueError, "No empty artwork boundary"):
            art.cuts(Image.new("L", (40, 100), 255), 2, vertical=True)


if __name__ == "__main__":
    unittest.main()
