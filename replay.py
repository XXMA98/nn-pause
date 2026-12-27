"""Read-only check of a local NN management panel image. Never drives a desktop."""
import argparse
from pathlib import Path

from PIL import Image
from templates import layout, pause_checks, pixels


def load_masks(path):
    specs = layout()
    with path.open("rb") as stream:
        raw = stream.read(131073)
    if len(raw) > 131072:
        raise ValueError("template too large")
    masks = {}
    for row in raw.decode("utf-8-sig").splitlines():
        parts = row.split(" ")
        key = parts[0]
        if key not in specs or key in masks or parts[1:-1] != list(map(str, specs[key])):
            raise ValueError("unknown, duplicate or misplaced template")
        _, _, w, h, _ = specs[key]
        bits = parts[-1]
        if len(bits) != w*h or set(bits) != {"0", "1"} or not 5*w*h <= 100*bits.count("1") <= 95*w*h:
            raise ValueError(f"{key}: invalid mask")
        masks[key] = bits
    if masks.keys() != specs.keys():
        raise ValueError("incomplete templates")
    if masks["pause"] == masks["off"] or masks["start"] == masks["end"]:
        raise ValueError("ambiguous templates")
    return specs, masks


def other_red_row(frame):
    for y in range(453, min(1100, frame.height - 115), 92):
        count = total = 0
        for j in range(0, 22, 4):
            for i in range(0, 96, 4):
                r, g, b = frame.getpixel((230 + i, y - 11 + j))
                total += 1
                count += r > 135 and r-g > 70 and r-b > 50
        if count * 2 > total:
            return True
    return False


def inspect_panel(candidate, screenshot):
    specs, masks = load_masks(candidate)
    with Image.open(screenshot, formats=["PNG"]) as source:
        if source.size not in ((1280, 900), (1280, 1400)) or source.n_frames != 1:
            raise ValueError("expected one 1280x900 or 1280x1400 client PNG")
        rgba = source.convert("RGBA")
        if rgba.getchannel("A").getextrema() != (255, 255):
            raise ValueError("transparent image")
        frame = rgba.convert("RGB")

    def crop(key):
        x, y, w, h, _ = specs[key]
        if key == "idleBottom":
            y += frame.height - 900
        return frame.crop((x, y, x + w, y + h))

    def matches(key):
        try:
            actual = pixels(key, crop(key), specs[key])
        except ValueError:
            return False
        bad = sum(a != b for a, b in zip(actual, masks[key]))
        tolerance = 0.055 if key in ("pause", "off") else 0.085
        return bad <= int(len(actual) * tolerance)

    for key in ("logo", "panel", "pubg", "start", "idleBottom"):
        if not matches(key):
            return "UNKNOWN " + key
    if other_red_row(frame):
        return "UNKNOWN another-red-row"
    if matches("off"):
        return "OFF_LABEL"
    if not matches("pause"):
        return "UNKNOWN timer"
    edge, glyph = pause_checks(crop("pause"), masks["pause"])
    if edge < 80 or glyph < 70:
        return "UNKNOWN pause-guard"
    return "PAUSE_LABEL"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("screenshot", type=Path)
    args = parser.parse_args()
    try:
        result = inspect_panel(args.candidate, args.screenshot)
    except (OSError, ValueError, Image.DecompressionBombError):
        parser.exit(2, "INVALID INPUT: check the mask file and PNG format.\n")
    print(result)
    return int(result.startswith("UNKNOWN"))


if __name__ == "__main__":
    raise SystemExit(main())
