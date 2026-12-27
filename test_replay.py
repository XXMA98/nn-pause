import subprocess
import sys
from pathlib import Path

from PIL import Image
from replay import inspect_panel
from templates import build, layout
from test_templates import LocalFixture


class ReplayTests(LocalFixture):
    def setUp(self):
        super().setUp()
        build(self.root)
        self.screen = self.root / "do-not-print.png"

    def panel(self, height=900, timer="pause", omit=None):
        frame = Image.new("RGB", (1280, height), (120, 120, 120))
        specs = layout()
        for key in ("logo", "panel", "pubg", "start", "idleBottom", timer):
            if key == omit:
                continue
            x, y, _, _, _ = specs[key]
            if key == "idleBottom":
                y += height - 900
            with Image.open(self.root / (key + ".png")) as tile:
                frame.paste(tile, (x, y))
        return frame

    def inspect(self, frame):
        frame.save(self.screen)
        return inspect_panel(self.out, self.screen)

    def test_both_heights_and_states(self):
        for height in (900, 1400):
            for label in ("pause", "off"):
                with self.subTest(height=height, label=label):
                    self.assertEqual(self.inspect(self.panel(height, label)), label.upper() + "_LABEL")

    def test_missing_controls(self):
        for key in ("logo", "panel", "pubg", "start", "idleBottom", "pause"):
            with self.subTest(key=key):
                self.assertTrue(self.inspect(self.panel(omit=key)).startswith("UNKNOWN"))

    def test_ambiguous_game_rows(self):
        frame = self.panel()
        frame.paste("red", (230, 442, 326, 464))
        self.assertEqual(self.inspect(frame), "UNKNOWN another-red-row")

    def test_changed_button_position(self):
        frame = self.panel(omit="pause")
        with Image.open(self.root / "pause.png") as tile:
            frame.paste(tile, (265, 251))
        self.assertEqual(self.inspect(frame), "UNKNOWN timer")

    def test_unchanged_mask_but_invalid_border(self):
        frame = self.panel()
        frame.paste("black", (253, 251, 327, 277))
        frame.putpixel((255, 253), (200, 30, 30))
        frame.paste("white", (269, 257, 309, 271))
        self.assertEqual(self.inspect(frame), "UNKNOWN pause-guard")

    def test_bad_image(self):
        for frame in [Image.new("RGB", (640, 450)), Image.new("RGBA", (1280, 900))]:
            with self.assertRaises(ValueError):
                self.inspect(frame)

    def test_corrupted_input(self):
        original = self.out.read_bytes()
        for raw in (original * 3, original.split(b"\n", 1)[1], original.replace(b"logo 74", b"logo 75"),
                    original.replace(b" 135 ", b" 135 x"), original + original.splitlines()[0]):
            self.out.write_bytes(raw)
            with self.assertRaises(ValueError):
                self.inspect(self.panel())

    def test_cli_read_only_and_private(self):
        script = Path(__file__).with_name("replay.py").resolve()
        for frame, code in [(self.panel(), 0), (self.panel(omit="start"), 1), (None, 2)]:
            if frame:
                frame.save(self.screen)
            else:
                self.screen.unlink()
            before = {p.name: p.read_bytes() for p in self.root.iterdir()}
            result = subprocess.run([sys.executable, str(script), str(self.out), str(self.screen)],
                                    cwd=self.root, capture_output=True, text=True, timeout=15)
            self.assertEqual(result.returncode, code)
            self.assertNotIn(str(self.root), result.stdout + result.stderr)
            self.assertNotIn(self.screen.name, result.stdout + result.stderr)
            self.assertEqual(before, {p.name: p.read_bytes() for p in self.root.iterdir()})
