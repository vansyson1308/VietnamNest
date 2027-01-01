#!/usr/bin/env python3
"""Measures TrueType letters without the shop library, for OutlineAreaTests.

    python3 outline_areas.py areas  FONT.ttf "HOSe..."   area and edge length, in cap heights
    python3 outline_areas.py pieces FONT.ttf             separate pieces of every Vietnamese letter

Areas and lengths are integrals along the curves themselves, so no chord tolerance is involved.
Overlapping contours would count twice: areas are only printed for letters without any.
"""
import struct
import sys

import numpy as np

VIETNAMESE = ("áàảãạăắằẳẵặâấầẩẫậđéèẻẽẹêếềểễệíìỉĩị"
              "óòỏõọôốồổỗộơớờởỡợúùủũụưứừửữựýỳỷỹỵ")
GAUSS_X, GAUSS_W = np.polynomial.legendre.leggauss(32)
GAUSS_T, GAUSS_W = (GAUSS_X + 1) / 2, GAUSS_W / 2


class Font:
    def __init__(self, path):
        self.data = open(path, "rb").read()
        count = struct.unpack_from(">H", self.data, 4)[0]
        self.tables = {}
        for i in range(count):
            tag, _, offset, _ = struct.unpack_from(">4sIII", self.data, 12 + 16 * i)
            self.tables[tag.decode("latin-1")] = offset
        self.long_loca = struct.unpack_from(">h", self.data, self.tables["head"] + 50)[0] == 1
        self.cmap = self.read_cmap()

    def read_cmap(self):
        base = self.tables["cmap"]
        for i in range(struct.unpack_from(">H", self.data, base + 2)[0]):
            platform, encoding, offset = struct.unpack_from(">HHI", self.data, base + 4 + 8 * i)
            if (platform, encoding) == (3, 1):
                return self.read_format4(base + offset)
        raise ValueError("no Windows Unicode character map")

    def read_format4(self, at):
        segments = struct.unpack_from(">H", self.data, at + 6)[0] // 2
        column = lambda k: struct.unpack_from(f">{segments}H", self.data, at + 14 + 2 * segments * k + 2 * (k > 0))
        ends, starts, deltas, offsets = column(0), column(1), column(2), column(3)
        offsets_at = at + 16 + 6 * segments
        found = {}
        for i in range(segments):
            for code in range(starts[i], min(ends[i], 0xFFFE) + 1):
                glyph = code
                if offsets[i]:
                    glyph = struct.unpack_from(">H", self.data, offsets_at + 2 * i + offsets[i] + 2 * (code - starts[i]))[0]
                if glyph or not offsets[i]:
                    found[code] = (glyph + deltas[i]) & 0xFFFF
        return found

    def contours(self, glyph):
        """Closed contours as lists of (x, y, on_curve)."""
        loca = self.tables["loca"]
        if self.long_loca:
            start, end = struct.unpack_from(">II", self.data, loca + 4 * glyph)
        else:
            start, end = (2 * v for v in struct.unpack_from(">HH", self.data, loca + 2 * glyph))
        if start == end:
            return []
        at = self.tables["glyf"] + start
        count = struct.unpack_from(">h", self.data, at)[0]
        return self.simple(at + 10, count) if count >= 0 else self.composite(at + 10)

    def simple(self, at, count):
        ends = struct.unpack_from(f">{count}H", self.data, at)
        at += 2 * count
        at += 2 + struct.unpack_from(">H", self.data, at)[0]
        flags = []
        while len(flags) < ends[-1] + 1:
            flag = self.data[at]
            at += 1
            repeat = 1
            if flag & 8:
                repeat += self.data[at]
                at += 1
            flags += [flag] * repeat
        axes = []
        for short, same in ((2, 16), (4, 32)):
            value, values = 0, []
            for flag in flags:
                if flag & short:
                    value += self.data[at] if flag & same else -self.data[at]
                    at += 1
                elif not flag & same:
                    value += struct.unpack_from(">h", self.data, at)[0]
                    at += 2
                values.append(value)
            axes.append(values)
        points = [(x, y, bool(f & 1)) for x, y, f in zip(*axes, flags)]
        return [points[a:b + 1] for a, b in zip((0,) + tuple(e + 1 for e in ends[:-1]), ends)]

    def composite(self, at):
        result, more = [], True
        while more:
            flags, glyph = struct.unpack_from(">HH", self.data, at)
            at += 4
            if not flags & 2:
                raise ValueError("point matching is not measured here")
            dx, dy = struct.unpack_from(">hh" if flags & 1 else ">bb", self.data, at)
            at += 4 if flags & 1 else 2
            count = 1 if flags & 8 else 2 if flags & 0x40 else 4 if flags & 0x80 else 0
            m = [v / 16384 for v in struct.unpack_from(f">{count}h", self.data, at)]
            at += 2 * count
            a, b, c, d = {0: (1, 0, 0, 1), 1: (m + m)[:1] + [0, 0] + m[:1], 2: m[:1] + [0, 0] + m[1:], 4: m}[count]
            for contour in self.contours(glyph):
                result.append([(a * x + c * y + dx, b * x + d * y + dy, on) for x, y, on in contour])
            more = flags & 0x20
        return result


def curves(contour):
    """Quadratics (p0, p1, p2); a straight line has its middle point halfway."""
    full = []
    for i, (x, y, on) in enumerate(contour):
        px, py, before = contour[i - 1]
        if not on and not before:
            full.append(((px + x) / 2, (py + y) / 2, True))
        full.append((x, y, on))
    first = next(i for i, p in enumerate(full) if p[2])
    full = full[first:] + full[:first + 1]
    result, i = [], 0
    while i < len(full) - 1:
        p0 = np.array(full[i][:2], float)
        if full[i + 1][2]:
            p2 = np.array(full[i + 1][:2], float)
            result.append((p0, (p0 + p2) / 2, p2))
            i += 1
        else:
            result.append((p0, np.array(full[i + 1][:2], float), np.array(full[i + 2][:2], float)))
            i += 2
    return result


def measure(contours):
    area = length = 0.0
    for contour in contours:
        for p0, p1, p2 in curves(contour):
            t = GAUSS_T[:, None]
            point = (1 - t) ** 2 * p0 + 2 * t * (1 - t) * p1 + t * t * p2
            slope = 2 * (1 - t) * (p1 - p0) + 2 * t * (p2 - p1)
            area += float(np.sum(GAUSS_W * (point[:, 0] * slope[:, 1] - point[:, 1] * slope[:, 0]))) / 2
            length += float(np.sum(GAUSS_W * np.hypot(slope[:, 0], slope[:, 1])))
    return abs(area), length


def spans(contours, y):
    """Filled stretches of a horizontal line, nonzero winding."""
    crossings = []
    for polygon in contours:
        a, b = polygon, np.roll(polygon, -1, axis=0)
        up = (a[:, 1] <= y) & (b[:, 1] > y)
        down = (a[:, 1] > y) & (b[:, 1] <= y)
        for mask, turn in ((up, 1), (down, -1)):
            p, q = a[mask], b[mask]
            xs = p[:, 0] + (y - p[:, 1]) / (q[:, 1] - p[:, 1]) * (q[:, 0] - p[:, 0])
            crossings += [(x, turn) for x in xs]
    crossings.sort()
    winding, result, begin = 0, [], 0.0
    for x, turn in crossings:
        if winding == 0:
            begin = x
        winding += turn
        if winding == 0 and x > begin:
            result.append((begin, x))
    return result


def raster(contours, lines=1500):
    """Pieces and area from scan lines: touching stretches on neighboring lines are one piece."""
    polygons = []
    for contour in contours:
        points = []
        for p0, p1, p2 in curves(contour):
            t = np.linspace(0, 1, 17)[:-1, None]
            points.append((1 - t) ** 2 * p0 + 2 * t * (1 - t) * p1 + t * t * p2)
        polygons.append(np.concatenate(points))
    low = min(p[:, 1].min() for p in polygons)
    high = max(p[:, 1].max() for p in polygons)
    step = (high - low) / lines
    parent, previous, area = [], [], 0.0

    def root(i):
        while parent[i] != i:
            i = parent[i]
        return i

    for k in range(lines):
        row = []
        for begin, end in spans(polygons, low + (k + 0.5) * step):
            mine = len(parent)
            parent.append(mine)
            area += (end - begin) * step
            for other_begin, other_end, other in previous:
                if begin < other_end and other_begin < end:
                    parent[root(other)] = root(mine)
            row.append((begin, end, mine))
        previous = row
    return len({root(i) for i in range(len(parent))}), area


def main():
    command, path = sys.argv[1:3]
    font = Font(path)
    letter = lambda c: font.contours(font.cmap[ord(c)])
    cap = max(y for contour in letter("H") for _, y, _ in contour)
    if command == "pieces":
        for letters in (VIETNAMESE, VIETNAMESE.upper()):
            print("".join(str(raster(letter(c))[0]) for c in letters))
        return
    for c in sys.argv[3]:
        area, length = measure(letter(c))
        filled = raster(letter(c))[1]
        if abs(filled / area - 1) > 0.005:
            print(f"// {c}: contours overlap, left out")
            continue
        print(f"'{c}', {area / cap ** 2:.6f}, {length / cap:.6f}")


if __name__ == "__main__":
    main()
