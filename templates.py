"""Build a local candidate from manually inspected NN control crops. No desktop access."""
import argparse
from pathlib import Path
from PIL import Image


def layout():
    code = Path(__file__).with_name("Watch.cs").read_text(encoding="utf-8-sig")
    rows = code.split('const string TemplateLayout=@"', 1)[1].split('";', 1)[0]
    specs = {}
    for row in rows.splitlines():
        name, *values = row.split()
        specs[name] = tuple(map(int, values))
    if len(specs) != 23:
        raise ValueError("Unexpected layout")
    return specs


def mask(name, image, spec):
    x, y, w, h, threshold = spec
    if image.format != "PNG" or image.size != (w, h) or image.n_frames != 1:
        raise ValueError(f"{name}: expected a single {w}x{h} PNG")
    rgba = image.convert("RGBA")
    if rgba.getchannel("A").getextrema() != (255, 255):
        raise ValueError(f"{name}: transparent pixels")
    u, v = (25, 12) if name in ("bottom", "idleBottom") else (2, 2)
    red, green, _, _ = rgba.getpixel((u, v))
    if name in ("pause", "plain", "bottom", "end") and not (red > 145 and red - green > 75):
        raise ValueError(f"{name}: expected a red button")
    if name in ("off", "start", "idleBottom") and max(red, green) > 90:
        raise ValueError(f"{name}: expected a dark button")
    bits = "".join("1" if g > threshold else "0" for g in rgba.getchannel("G").tobytes())
    if not 5 * len(bits) <= 100 * bits.count("1") <= 95 * len(bits):
        raise ValueError(f"{name}: insufficient contrast")
    return bits


def build(directory):
    specs = layout()
    masks = {}
    for name, spec in specs.items():
        with Image.open(directory / (name + ".png"), formats=["PNG"]) as image:
            masks[name] = mask(name, image, spec)
    for a, b in (("pause", "off"), ("start", "end")):
        if masks[a] == masks[b]:
            raise ValueError(f"{a} and {b}: identical masks")
    lines = [" ".join([name, *map(str, spec), masks[name]]) for name, spec in specs.items()]
    target = directory / "shapes.candidate.txt"
    with target.open("x", encoding="ascii", newline="\n") as out:
        out.write("\n".join(lines) + "\n")
    return target


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", nargs="?", type=Path)
    args = parser.parse_args()
    if args.directory is None:
        print("name x y width height green_threshold")
        for key, geometry in layout().items():
            print(key, *geometry)
    else:
        try:
            build(args.directory)
        except (OSError, ValueError) as error:
            parser.error(str(error))
        print("23 masks saved as shapes.candidate.txt. Not activated.")
