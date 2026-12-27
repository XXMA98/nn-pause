import tempfile
import unittest
from pathlib import Path
from PIL import Image
from templates import build, layout

class LocalFixture(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.out = self.root / "shapes.candidate.txt"
        for name, (_, _, w, h, t) in layout().items():
            red = name in ("pause", "plain", "bottom", "end")
            im = Image.new("RGB", (w, h), (200, 30, 30) if red else (0, 0, 0))
            im.paste("white", (w // 2 if red else w // 3, 0, w, h))
            if name == "pause":
                im.paste((200, 30, 30), (0, 0, w, h))
                im.paste("white", (16, 6, 56, 20))
            im.save(self.root / (name + ".png"))

class TemplateTests(LocalFixture):
    def test_rejects_bad_pause_border_and_nonwhite_glyph(self):
        for background, glyph in [("black", "white"), ((200, 30, 30), "lime")]:
            with self.subTest(background=background):
                im = Image.new("RGB", (74, 26), background)
                im.putpixel((2, 2), (200, 30, 30))
                im.paste(glyph, (16, 6, 56, 20))
                im.save(self.root / "pause.png")
                with self.assertRaisesRegex(ValueError, "border or white"):
                    build(self.root)
                self.assertFalse(self.out.exists())

    def test_complete_no_overwrite(self):
        live = self.root / "shapes.txt"
        live.write_bytes(b"keep")
        self.assertEqual(build(self.root), self.out)
        rows = self.out.read_text().splitlines()
        self.assertEqual(len(rows), 23)
        for row in rows:
            key, x, y, w, h, t, bits = row.split()
            self.assertEqual(len(bits), int(w) * int(h))
            self.assertEqual(set(bits), set("01"))
        with self.assertRaises(FileExistsError):
            build(self.root)
        self.assertEqual(live.read_bytes(), b"keep")

    def test_rejected_crops(self):
        for size, color in [((75, 26), "red"), ((74, 26), "red"),
                            ((74, 26), "black"), ((74, 26), (200, 30, 30, 0))]:
            with self.subTest(size=size, color=color):
                Image.new("RGBA", size, color).save(self.root / "pause.png")
                with self.assertRaises(ValueError):
                    build(self.root)
                self.assertFalse(self.out.exists())

    def test_identical_states(self):
        im = Image.new("RGB", (74, 26), "black")
        im.paste("white", (16, 6, 56, 20))
        im.save(self.root / "off.png")
        with self.assertRaisesRegex(ValueError, "identical"):
            build(self.root)
        self.assertFalse(self.out.exists())

    def test_missing_crop(self):
        (self.root / "dlgWideGo.png").unlink()
        with self.assertRaises(FileNotFoundError):
            build(self.root)
        self.assertFalse(self.out.exists())

    def test_threshold_is_strict(self):
        im = Image.new("RGB", (94, 22), (0, 135, 0))
        im.paste((0, 136, 0), (47, 0, 94, 22))
        im.save(self.root / "logo.png")
        row = build(self.root).read_text().splitlines()[0]
        self.assertEqual(row.split()[-1], ("0" * 47 + "1" * 47) * 22)

if __name__ == "__main__":
    unittest.main()
