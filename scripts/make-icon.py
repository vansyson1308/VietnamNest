#!/usr/bin/env python3
"""Draws the app icon: VietnamNest.svg becomes VietnamNest.ico, 16 to 256 pixels.

Needs only Python. The SVG holds nothing but <rect> and <polygon>, which is all this reads;
shapes with class="detail" are left out of the sizes too small to show them.

    python scripts/make-icon.py                 # writes src/OpenNest/Resources/VietnamNest.ico
    python scripts/make-icon.py --png 256 out.png
"""

import argparse
import math
import struct
import sys
import xml.etree.ElementTree as ET
import zlib
from pathlib import Path

RESOURCES = Path(__file__).resolve().parents[1] / "src" / "OpenNest" / "Resources"
SVG = RESOURCES / "VietnamNest.svg"
ICO = RESOURCES / "VietnamNest.ico"
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
SMALLEST_WITH_DETAIL = 32
SAMPLES = 8  # per pixel, each way


def shapes(svg_path):
    """[(points, (r, g, b), is_detail)] in drawing order, and the width of the square they are on."""
    root = ET.parse(svg_path).getroot()
    found = []
    for element in root.iter():
        tag = element.tag.rsplit("}", 1)[-1]
        if tag == "rect":
            x, y, w, h, r = (float(element.get(name, 0)) for name in ("x", "y", "width", "height", "rx"))
            points = rounded(x, y, w, h, r)
        elif tag == "polygon":
            numbers = [float(n) for n in element.get("points").replace(",", " ").split()]
            points = list(zip(numbers[::2], numbers[1::2]))
        elif tag == "svg":
            continue
        else:
            sys.exit(f"{svg_path.name}: <{tag}> is not supported; use rect and polygon.")
        color = element.get("fill").lstrip("#")
        found.append((points, tuple(int(color[i:i + 2], 16) for i in (0, 2, 4)), element.get("class") == "detail"))
    return found, float(root.get("viewBox").split()[2])


def rounded(x, y, w, h, r):
    if r == 0:
        return [(x, y), (x + w, y), (x + w, y + h), (x, y + h)]
    corners = [(x + w - r, y + r, -90), (x + w - r, y + h - r, 0), (x + r, y + h - r, 90), (x + r, y + r, 180)]
    return [(cx + r * math.cos(math.radians(start + step * 5)), cy + r * math.sin(math.radians(start + step * 5)))
            for cx, cy, start in corners for step in range(19)]


def coverage(points, size, scale):
    """How much of each pixel the polygon covers, 0 to 1, by SAMPLES x SAMPLES samples (even-odd)."""
    grid = [[0] * size for _ in range(size)]
    edges = [(a, b) for a, b in zip(points, points[1:] + points[:1]) if a[1] != b[1]]
    for line in range(size * SAMPLES):
        y = (line + 0.5) / SAMPLES / scale
        crossings = sorted(a[0] + (y - a[1]) * (b[0] - a[0]) / (b[1] - a[1])
                           for a, b in edges if min(a[1], b[1]) <= y < max(a[1], b[1]))
        row = grid[line // SAMPLES]
        for left, right in zip(crossings[::2], crossings[1::2]):
            first = max(0, math.ceil(left * scale * SAMPLES - 0.5))
            last = min(size * SAMPLES, math.ceil(right * scale * SAMPLES - 0.5))
            for sample in range(first, last):
                row[sample // SAMPLES] += 1
    return [[count / SAMPLES ** 2 for count in row] for row in grid]


def draw(found, width, size):
    """Rows of (r, g, b, a) bytes."""
    image = [[(0.0, 0.0, 0.0, 0.0)] * size for _ in range(size)]
    for points, color, is_detail in found:
        if is_detail and size < SMALLEST_WITH_DETAIL:
            continue
        for row, covered in zip(image, coverage(points, size, size / width)):
            for x, alpha in enumerate(covered):
                if alpha:
                    below = row[x]
                    row[x] = tuple(color[i] * alpha + below[i] * (1 - alpha) for i in range(3)) \
                        + (alpha + below[3] * (1 - alpha),)
    # Above, colors were kept multiplied by alpha; a picture file wants them plain.
    return [[tuple(round(c / a) for c in rgb) + (round(a * 255),) if a else (0, 0, 0, 0)
             for *rgb, a in row] for row in image]


def png(rows):
    size = len(rows)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    raw = b"".join(b"\0" + bytes(v for pixel in row for v in pixel) for row in rows)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)) \
        + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")


def bitmap(rows):
    """The uncompressed form small sizes need: old Windows parts read no PNG inside an icon."""
    size = len(rows)
    header = struct.pack("<IiiHHIIiiII", 40, size, size * 2, 1, 32, 0, 0, 0, 0, 0, 0)
    colors = b"".join(bytes((b, g, r, a)) for row in reversed(rows) for r, g, b, a in row)
    stride = (size + 31) // 32 * 4
    mask = b"".join(
        int("".join("0" if pixel[3] else "1" for pixel in row).ljust(stride * 8, "0"), 2).to_bytes(stride, "big")
        for row in reversed(rows))
    return header + colors + mask


def icon(found, width):
    images = [(size, bitmap(rows) if size < 256 else png(rows))
              for size in SIZES for rows in [draw(found, width, size)]]
    offset = 6 + 16 * len(images)
    directory, data = struct.pack("<HHH", 0, 1, len(images)), b""
    for size, content in images:
        directory += struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(content), offset + len(data))
        data += content
    return directory + data


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--png", nargs=2, metavar=("SIZE", "FILE"), help="write one size as a picture")
    args = parser.parse_args()
    found, width = shapes(SVG)
    if args.png:
        Path(args.png[1]).write_bytes(png(draw(found, width, int(args.png[0]))))
    else:
        ICO.write_bytes(icon(found, width))


if __name__ == "__main__":
    main()
