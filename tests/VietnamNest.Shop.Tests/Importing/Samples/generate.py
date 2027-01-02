#!/usr/bin/env python3
"""Writes the sample drawings and truth.json with nothing but the standard library.

The truth comes from closed formulas or from sampling each curve 200,000 times here, never from the
program under test. Run from this folder: python3 generate.py
"""
import json
import math
import zlib
from pathlib import Path

HERE = Path(__file__).parent
TRUTH = {}


def truth(name, **values):
    TRUTH[name] = values


def measure(curve, steps=200_000):
    """Area and length of the closed curve t -> (x, y), t from 0 to 1."""
    area = length = 0.0
    x0, y0 = curve(0.0)
    for i in range(1, steps + 1):
        x1, y1 = curve(i / steps)
        area += x0 * y1 - x1 * y0
        length += math.hypot(x1 - x0, y1 - y0)
        x0, y0 = x1, y1
    return abs(area) / 2, length


# --- DXF ------------------------------------------------------------------------------------------


class Dxf:
    def __init__(self, version="AC1015", units=4):
        self.version, self.units = version, units
        self.layers, self.blocks, self.entities = {"0": (7, 0)}, [], []
        self.handle = 0x100

    def next_handle(self):
        self.handle += 1
        return f"{self.handle:X}"

    def save_r12(self, name):
        out = [(0, "SECTION"), (2, "HEADER"), (9, "$ACADVER"), (1, self.version), (0, "ENDSEC")]
        out += [(0, "SECTION"), (2, "TABLES"), (0, "TABLE"), (2, "LTYPE"), (70, 1), (0, "LTYPE"), (2, "CONTINUOUS"), (70, 64),
                (3, "Solid line"), (72, 65), (73, 0), (40, 0), (0, "ENDTAB"), (0, "TABLE"), (2, "LAYER"), (70, len(self.layers))]
        for layer, (color, flags) in self.layers.items():
            out += [(0, "LAYER"), (2, layer), (70, flags), (62, color), (6, "CONTINUOUS")]
        out += [(0, "ENDTAB"), (0, "ENDSEC"), (0, "SECTION"), (2, "BLOCKS")]
        for block, base, content in self.blocks:
            out += [(0, "BLOCK"), (8, "0"), (2, block), (70, 0), (10, base[0]), (20, base[1]), (30, 0), (3, block), (1, "")]
            for entity in content:
                out += entity
            out += [(0, "ENDBLK"), (8, "0")]
        out += [(0, "ENDSEC"), (0, "SECTION"), (2, "ENTITIES")]
        for entity in self.entities:
            out += entity
        out += [(0, "ENDSEC"), (0, "EOF")]
        write_pairs(name, [pair for pair in out if pair[0] not in (5, 100)])

    def entity(self, kind, layer, subclasses, extra=()):
        """subclasses: list of (marker, [(code, value), ...])"""
        out = [(0, kind), (5, self.next_handle()), (100, "AcDbEntity"), (8, layer), *extra]
        for marker, pairs in subclasses:
            if marker:
                out.append((100, marker))
            out.extend(pairs)
        return out

    def line(self, x1, y1, x2, y2, layer="0", extra=()):
        return self.entity("LINE", layer, [("AcDbLine", [(10, x1), (20, y1), (30, 0), (11, x2), (21, y2), (31, 0)])], extra)

    def circle(self, x, y, r, layer="0", extra=(), normal=1):
        body = [(10, x), (20, y), (30, 0), (40, r)] + ([(210, 0), (220, 0), (230, normal)] if normal != 1 else [])
        return self.entity("CIRCLE", layer, [("AcDbCircle", body)], extra)

    def arc(self, x, y, r, a, b, layer="0", normal=1):
        plane = [(210, 0), (220, 0), (230, normal)] if normal != 1 else []
        return self.entity("ARC", layer, [("AcDbCircle", [(10, x), (20, y), (30, 0), (40, r), *plane]),
                                          ("AcDbArc", [(50, a), (51, b)])])

    def polyline(self, points, closed=True, layer="0", extra=()):
        body = [(90, len(points)), (70, 1 if closed else 0)]
        for p in points:
            body += [(10, p[0]), (20, p[1])]
            if len(p) > 2 and p[2]:
                body.append((42, p[2]))
        return self.entity("LWPOLYLINE", layer, [("AcDbPolyline", body)], extra)

    def rectangle(self, x, y, w, h, layer="0", extra=()):
        return self.polyline([(x, y), (x + w, y), (x + w, y + h), (x, y + h)], True, layer, extra)

    def insert(self, name, x, y, sx=1, sy=1, turn=0, columns=1, rows=1, dx=0, dy=0, layer="0"):
        return self.entity("INSERT", layer, [("AcDbBlockReference", [
            (2, name), (10, x), (20, y), (30, 0), (41, sx), (42, sy), (43, 1), (50, turn),
            (70, columns), (71, rows), (44, dx), (45, dy)])])

    def text(self, words, x, y, h=10, layer="0"):
        return self.entity("TEXT", layer, [("AcDbText", [(10, x), (20, y), (30, 0), (40, h), (1, words)]),
                                           ("AcDbText", [])])

    def add(self, *entities):
        self.entities.extend(entities)

    def save(self, name):
        if self.version == "AC1009":
            self.save_r12(name)
            return
        out = [(0, "SECTION"), (2, "HEADER"), (9, "$ACADVER"), (1, self.version)]
        if self.units is not None:
            out += [(9, "$INSUNITS"), (70, self.units)]
        out += [(9, "$HANDSEED"), (5, "FFFF"), (0, "ENDSEC")]
        out += [(0, "SECTION"), (2, "TABLES")]
        out += [(0, "TABLE"), (2, "LTYPE"), (5, "5"), (100, "AcDbSymbolTable"), (70, 2)]
        for handle, kind in (("14", "ByBlock"), ("15", "ByLayer"), ("16", "Continuous"), ("17", "CENTER")):
            out += [(0, "LTYPE"), (5, handle), (100, "AcDbSymbolTableRecord"), (100, "AcDbLinetypeTableRecord"),
                    (2, kind), (70, 0), (3, ""), (72, 65), (73, 0), (40, 0)]
        out += [(0, "ENDTAB"), (0, "TABLE"), (2, "LAYER"), (5, "2"), (100, "AcDbSymbolTable"), (70, len(self.layers))]
        for layer, (color, flags) in self.layers.items():
            out += [(0, "LAYER"), (5, self.next_handle()), (100, "AcDbSymbolTableRecord"), (100, "AcDbLayerTableRecord"),
                    (2, layer), (70, flags), (62, color), (6, "Continuous")]
        records = ["*Model_Space", "*Paper_Space"] + [b[0] for b in self.blocks]
        out += [(0, "ENDTAB"), (0, "TABLE"), (2, "BLOCK_RECORD"), (5, "1"), (100, "AcDbSymbolTable"), (70, len(records))]
        handles = {}
        for record in records:
            handles[record] = self.next_handle()
            out += [(0, "BLOCK_RECORD"), (5, handles[record]), (100, "AcDbSymbolTableRecord"),
                    (100, "AcDbBlockTableRecord"), (2, record)]
        out += [(0, "ENDTAB"), (0, "ENDSEC"), (0, "SECTION"), (2, "BLOCKS")]
        for record, base, content in [("*Model_Space", (0, 0), []), ("*Paper_Space", (0, 0), [])] + self.blocks:
            out += [(0, "BLOCK"), (5, self.next_handle()), (330, handles[record]), (100, "AcDbEntity"), (8, "0"),
                    (100, "AcDbBlockBegin"), (2, record), (70, 0), (10, base[0]), (20, base[1]), (30, 0), (3, record), (1, "")]
            for entity in content:
                out += entity
            out += [(0, "ENDBLK"), (5, self.next_handle()), (330, handles[record]), (100, "AcDbEntity"), (8, "0"),
                    (100, "AcDbBlockEnd")]
        out += [(0, "ENDSEC"), (0, "SECTION"), (2, "ENTITIES")]
        for entity in self.entities:
            out += entity
        out += [(0, "ENDSEC"), (0, "EOF")]
        write_pairs(name, out)


def old_blocks():
    """R12 with blocks and layers the way AutoCAD 12 wrote them: no handles, no class markers."""
    d = Dxf("AC1009", None)
    d.layers.update({"CAT": (1, 0), "KHAC": (5, 0), "TAT": (-3, 0)})
    d.blocks.append(("TAM", (0, 0), [d.line(0, 0, 30, 0), d.line(30, 0, 0, 40), d.line(0, 40, 0, 0), d.circle(8, 8, 4)]))
    d.add(d.insert("TAM", 0, 0, layer="CAT"), d.insert("TAM", 200, 0, 2, 2, 90, layer="CAT"), d.line(5, 20, 10, 20, "KHAC"),
          d.circle(300, 300, 5, "TAT"))
    d.save("r12.dxf")
    truth("r12.dxf", pieces=2, holes=2, area=5 * (600 - 16 * math.pi), length=3 * (120 + 8 * math.pi))


def write_pairs(name, pairs):
    text = "".join(f"{code:>3}\n{repr(value) if isinstance(value, float) else value}\n" for code, value in pairs)
    (HERE / name).write_text(text, encoding="utf-8", newline="\n")


def rounded(x, y, w, h, r):
    b = math.tan(math.pi / 8)
    return [(x + r, y), (x + w - r, y, b), (x + w, y + r), (x + w, y + h - r, b),
            (x + w - r, y + h), (x + r, y + h, b), (x, y + h - r), (x, y + r, b)]


def flange():
    d = Dxf()
    d.add(d.polyline(rounded(10, 20, 100, 60, 10)), d.circle(60, 50, 15))
    for x in (22, 98):
        for y in (32, 68):
            d.add(d.circle(x, y, 4))
    d.save("mặt bích inox304 3mm x10.dxf")
    truth("mặt bích inox304 3mm x10.dxf", pieces=1, holes=5, width=100, height=60,
          area=6000 - (4 - math.pi) * 100 - math.pi * 225 - 4 * math.pi * 16,
          length=2 * (80 + 40) + 2 * math.pi * 10 + 2 * math.pi * 15 + 4 * 2 * math.pi * 4)


def blocks():
    """Blocks turned, stretched, mirrored, in rows, inside other blocks, on layer 0, on layers off and frozen."""
    d = Dxf()
    d.layers.update({"CAT": (1, 0), "TAT": (-3, 0), "DONG": (4, 1)})
    d.blocks.append(("ve", (5, 5), [d.polyline([(5, 5), (25, 5), (5, 15)]), d.line(0, 0, 50, 50, "TAT")]))
    d.blocks.append(("cap", (0, 0), [d.insert("ve", 0, 0), d.circle(100, 0, 10)]))
    d.add(d.insert("ve", 0, 0, layer="CAT"),
          d.insert("ve", 0, 100, 2, 3, 90, layer="CAT"),
          d.insert("ve", 200, 0, -1, 1, layer="CAT"),
          d.insert("ve", 300, 0, columns=3, rows=2, dx=30, dy=40, layer="CAT"),
          d.insert("cap", 0, 300, 2, 2, layer="CAT"),
          d.insert("cap", 0, 500, layer="DONG"),
          d.circle(500, 500, 30, "TAT"))
    d.save("blocks.dxf")
    small, hyp = 100.0, math.hypot(20, 10)
    truth("blocks.dxf", pieces=11, holes=0,
          area=small * (1 + 6 + 1 + 6 + 4) + math.pi * 400,
          length=(30 + hyp) * (1 + 1 + 6 + 2) + (40 + 30 + math.hypot(40, 30)) + 2 * math.pi * 20)


def curves():
    """A circle as a rational spline, an ellipse, a plain spline closed by a line, and arcs seen from behind."""
    d = Dxf()
    w = math.sqrt(0.5)
    ring = [(20, 0, 1), (20, 20, w), (0, 20, 1), (-20, 20, w), (-20, 0, 1), (-20, -20, w), (0, -20, 1), (20, -20, w), (20, 0, 1)]
    knots = [0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 4]
    d.add(spline(d, 2, ring, knots, 4 + 8 + 1, rational=True))
    d.add(d.entity("ELLIPSE", "0", [("AcDbEllipse", [(10, 100), (20, 0), (30, 0), (11, 24.0), (21, 18.0), (31, 0),
                                                     (210, 0), (220, 0), (230, 1), (40, 0.5), (41, 0), (42, 2 * math.pi)])]))
    hump = [(200, 0, 1), (210, 60, 1), (250, -20, 1), (260, 40, 1), (280, 0, 1)]
    d.add(spline(d, 3, hump, [0, 0, 0, 0, 0.5, 1, 1, 1, 1], 8), d.line(280, 0, 200, 0))
    # Seen from behind, x is counted the other way: this half circle bulges up from x 380 to 420.
    d.add(d.arc(-400, 0, 20, 0, 180, normal=-1), d.line(380, 0, 420, 0))
    d.save("curves.dxf")

    def bezier(p0, p1, p2, p3, t):
        s = 1 - t
        return tuple(s**3 * p0[i] + 3 * s * s * t * p1[i] + 3 * s * t * t * p2[i] + t**3 * p3[i] for i in (0, 1))

    # Inserting the middle knot once more by hand splits the spline into two plain cubic curves.
    p = [(x, y) for x, y, _ in hump]
    mid = lambda a, b: ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
    left, right = mid(p[1], p[2]), mid(p[2], p[3])
    center = mid(left, right)

    def outline(t):
        if t < 1 / 3:
            return bezier(p[0], p[1], left, center, t * 3)
        if t < 2 / 3:
            return bezier(center, right, p[3], p[4], t * 3 - 1)
        s = t * 3 - 2
        return 280 - 80 * s, 0.0

    hump_area, hump_length = measure(outline)
    oval = measure(lambda t: (30 * math.cos(2 * math.pi * t), 15 * math.sin(2 * math.pi * t)))
    truth("curves.dxf", pieces=4, holes=0,
          area=math.pi * 400 + oval[0] + hump_area + math.pi * 200,
          length=2 * math.pi * 20 + oval[1] + hump_length + math.pi * 20 + 40)


def spline(d, degree, controls, knots, flags, rational=False):
    body = [(210, 0), (220, 0), (230, 1), (70, flags), (71, degree), (72, len(knots)), (73, len(controls)), (74, 0)]
    body += [(40, k) for k in knots]
    if rational:
        body += [(41, w) for _, _, w in controls]
    for x, y, _ in controls:
        body += [(10, x), (20, y), (30, 0)]
    return d.entity("SPLINE", "0", [("AcDbSpline", body)])


def broken():
    """One of each fault; the comments give what must be found."""
    d = Dxf()
    # A rectangle 50 x 30 in loose lines; one corner 0.1 short, one side drawn again backwards.
    d.add(d.line(0, 0, 50, 0), d.line(50, 0, 50, 30), d.line(50, 30, 0, 30), d.line(0, 30, 0, 0.1),
          d.line(50, 30, 50, 0))
    # A closed square with a loose line 10 long lying on its lower side, and the square drawn again.
    d.add(d.rectangle(100, 0, 40, 40), d.line(110, 0, 120, 0), d.rectangle(100, 0, 40, 40))
    # Two overlapping halves of one side: 30 of the 60 is drawn twice.
    d.add(d.line(200, 0, 245, 0), d.line(215, 0, 260, 0), d.line(260, 0, 260, 20), d.line(260, 20, 200, 20),
          d.line(200, 20, 200, 0))
    # A gap of 1.5 that must stay open.
    d.add(d.polyline([(300, 1.5), (300, 20), (340, 20), (340, 0), (300, 0)], False))
    # A point-sized line and a speck.
    d.add(d.line(400, 0, 400, 0), d.circle(400, 0, 0.2))
    # Two squares that share a side drawn once.
    d.add(d.line(500, 0, 520, 0), d.line(520, 0, 540, 0), d.line(540, 0, 540, 20), d.line(540, 20, 520, 20),
          d.line(520, 20, 500, 20), d.line(500, 20, 500, 0), d.line(520, 0, 520, 20))
    # A half circle drawn twice, the second time cut in two at another place, and its base.
    d.add(d.arc(600, 0, 25, 0, 180), d.arc(600, 0, 25, 0, 70), d.arc(600, 0, 25, 70, 180), d.line(575, 0, 625, 0))
    d.save("broken.dxf")
    speck = math.pi * 0.04
    truth("broken.dxf", pieces=7, holes=0,
          area=1500 + 1600 + 1200 + speck + 800 + math.pi * 625 / 2,
          duplicate=30 + 10 + 160 + 30 + math.pi * 25, fixed_gap=0.1, open_gap=1.5)


def hatches():
    """A filled ring with no lines, and a filled square with the same square drawn round it."""
    d = Dxf()
    d.layers["TO"] = (5, 0)
    arc_edges = [(72, 2), (10, 0), (20, 0), (40, 30), (50, 0), (51, 180), (73, 1),
                 (72, 1), (10, -30), (20, 0), (11, 30), (21, 0)]
    clockwise = [(72, 2), (10, 0), (20, 0), (40, 10), (50, 270), (51, 630), (73, 0)]
    d.add(hatch(d, [(92, 1), (93, 2), *arc_edges, (97, 0)]))
    d.add(hatch(d, [(92, 1), (93, 1), *clockwise, (97, 0)], (0, 100)))
    square = [(92, 3), (72, 0), (73, 1), (93, 4), (10, 100), (20, 0), (10, 140), (20, 0), (10, 140), (20, 40), (10, 100),
              (20, 40), (97, 0)]
    d.add(hatch(d, square), d.rectangle(100, 0, 40, 40))
    d.save("hatches.dxf")
    truth("hatches.dxf", pieces=3, holes=0, area=math.pi * 450 + math.pi * 100 + 1600,
          length=math.pi * 30 + 60 + 2 * math.pi * 10 + 160)


def hatch(d, boundary, move=(0, 0)):
    moved = [(c, v + move[0]) if c in (10, 11) and move[0] else (c, v + move[1]) if c in (20, 21) and move[1] else (c, v) for c, v in boundary]
    return d.entity("HATCH", "TO", [("AcDbHatch", [(10, 0), (20, 0), (30, 0), (210, 0), (220, 0), (230, 1), (2, "SOLID"),
                                                   (70, 1), (71, 0), (91, 1), *moved, (75, 0), (76, 1), (98, 0)])])


def sizes():
    inch = 25.4
    d = Dxf(units=1)
    d.add(d.polyline([(0, 0), (120 / inch, 0), (120 / inch, 35 / inch), (80 / inch, 35 / inch), (80 / inch, 90 / inch), (0, 90 / inch)]))
    d.save("inch.dxf")
    truth("inch.dxf", suggested=inch)

    d = Dxf(units=1)
    d.add(d.polyline([(0, 0), (120, 0), (120, 35), (80, 35), (80, 90), (0, 90)]))
    d.save("template.dxf")
    truth("template.dxf", suggested=None)

    d = Dxf(units=None)
    f = 72 / inch
    d.add(d.polyline([(0, 0), (120 * f, 0), (120 * f, 35 * f), (80 * f, 35 * f), (80 * f, 90 * f), (0, 90 * f)]))
    d.save("points.dxf")
    truth("points.dxf", suggested=inch / 72)

    d = Dxf()
    d.add(d.polyline([(0, 0), (33, 0), (33, 21), (0, 17)]))
    for words, x1, y1, x2, y2, turn in (("330", 0, 0, 33, 0, 0), ("210", 33, 0, 33, 21, 90)):
        d.add(d.entity("DIMENSION", "0", [
            ("AcDbDimension", [(10, x2), (20, y2), (30, 0), (11, x1), (21, y1), (31, 0), (70, 32), (1, words), (3, "Standard")]),
            ("AcDbAlignedDimension", [(13, x1), (23, y1), (33, 0), (14, x2), (24, y2), (34, 0), (50, turn)]),
            ("AcDbRotatedDimension", [])]))
    d.save("dimensions.dxf")
    truth("dimensions.dxf", suggested=10)

    d = Dxf()
    d.add(d.rectangle(0, 0, 244, 122), d.text("TỈ LỆ 1:10", 0, -20), d.text("CÀ PHÊ AN", 0, 50))
    d.save("scale.dxf")
    truth("scale.dxf", suggested=10, texts=["TỈ LỆ 1:10", "CÀ PHÊ AN"])


def layers():
    d = Dxf()
    d.layers.update({"CAT": (1, 0), "KHAC": (5, 0), "Đường chấn": (3, 0)})
    d.add(d.rectangle(0, 0, 200, 100, "CAT"), d.circle(50, 50, 10, "CAT"), d.polyline([(100, 20), (180, 80)], False, "KHAC"),
          d.line(0, 80, 200, 80, "Đường chấn"), d.line(-10, 50, 210, 50, "CAT", [(6, "CENTER")]))
    d.save("layers.dxf")
    truth("layers.dxf", pieces=1, holes=1, area=20000 - math.pi * 100, length=600 + 20 * math.pi, marks=1)


def repeats():
    """Four equal brackets, one of them turned 30 degrees and one a mirror image, and a frame round all."""
    d = Dxf()
    bracket = [(0, 0), (40, 0), (40, 10), (15, 10), (15, 30), (0, 30)]
    c, s = math.cos(math.radians(30)), math.sin(math.radians(30))
    d.add(d.polyline(bracket), d.circle(7, 7, 3))
    d.add(d.polyline([(x + 100, y) for x, y in bracket[2:] + bracket[:2]]), d.circle(107, 7, 3))
    d.add(d.polyline([(200 + x * c - y * s, x * s + y * c) for x, y in bracket]), d.circle(200 + 7 * c - 7 * s, 7 * s + 7 * c, 3))
    d.add(d.polyline([(300 - x, y) for x, y in bracket]), d.circle(293, 7, 3))
    d.add(d.rectangle(-20, -20, 400, 100))
    d.save("repeats.dxf")
    truth("repeats.dxf", area=(400 + 300) - 9 * math.pi)


def old():
    """R12 as old programs write it: no tables, no handles, POLYLINE with VERTEX."""
    pairs = [(0, "SECTION"), (2, "ENTITIES"), (0, "POLYLINE"), (8, "0"), (66, 1), (70, 1)]
    for p in rounded(0, 0, 80, 40, 5):
        pairs += [(0, "VERTEX"), (8, "0"), (10, p[0]), (20, p[1])] + ([(42, p[2])] if len(p) > 2 else [])
    pairs += [(0, "SEQEND"), (8, "0"), (0, "CIRCLE"), (8, "0"), (10, 40), (20, 20), (40, 6), (0, "ENDSEC"), (0, "EOF")]
    write_pairs("old.dxf", pairs)
    truth("old.dxf", pieces=1, holes=1, area=3200 - (4 - math.pi) * 25 - math.pi * 36,
          length=2 * (70 + 30) + 10 * math.pi + 12 * math.pi)


# --- SVG ------------------------------------------------------------------------------------------


def svgs():
    (HERE / "shapes.svg").write_text("""<?xml version="1.0" encoding="UTF-8"?>
<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="300mm" height="200mm" viewBox="0 0 30000 20000">
  <style>.cut{fill:none;stroke:#f00} .solid{fill:#00f;stroke:none} .gone{display:none}</style>
  <defs>
    <path id="tam" d="M0 0h1000v1000H500z"/>
    <symbol id="o" viewBox="0 0 10 10"><circle cx="5" cy="5" r="5"/></symbol>
  </defs>
  <g id="CAT" class="cut">
    <rect x="1000" y="1000" width="8000" height="5000" rx="500"/>
    <path d="M5000,2500a1000 1000 0 1 0 .001 0z"/>
    <use xlink:href="#tam" x="10000" y="1000" transform="rotate(30 10000 1000) scale(2 1)"/>
  </g>
  <g class="solid" transform="matrix(1 0 0 1 15000 1000)">
    <path fill-rule="evenodd" d="M0 0H4000V4000H0ZM1000 1000H3000V3000H1000Z"/>
    <path d="M6000 0h2000v2000h-2000zM7000 1000h2000v2000h-2000z"/>
    <use href="#o" x="0" y="6000" width="2000" height="2000"/>
    <polygon points="6000,6000 8000,6000 7000,8000"/>
  </g>
  <rect class="gone" width="100" height="100"/>
  <rect fill="none" stroke="none" width="100" height="100"/>
  <path class="cut" d="M1000 10000q1000 2000 2000 0t2000 0 2000 0v4000h-6000z"/>
</svg>
""", encoding="utf-8")
    hump = measure(lambda t: (2 * t * (1 - t) * 10 + t * t * 20, 2 * t * (1 - t) * 20) if t <= 1 else (0, 0))
    wave = hump_length = 0.0
    x0 = y0 = 0.0
    for i in range(1, 100_001):
        t = i / 100_000
        x, y = 2 * t * (1 - t) * 10 + t * t * 20, 2 * t * (1 - t) * 20
        hump_length += math.hypot(x - x0, y - y0)
        x0, y0 = x, y
    hump_area = hump[0]
    wave = 60 * 40 - hump_area  # down, up, down: one hump of the three is left over
    shear = (1000 * 1000 - 500 * 1000 / 2) * 2 / 10_000  # the trapezoid 1000 above, 500 below, twice as wide
    points = [(0, 0), (20, 0), (20, 10), (10, 10)]
    shear_length = sum(math.dist(points[i], points[(i + 1) % 4]) for i in range(4))
    truth("shapes.svg", pieces=7, holes=2,
          area=80 * 50 - (4 - math.pi) * 25 - math.pi * 100 + shear + (1600 - 400) + 700 + math.pi * 100 + 200 + wave,
          length=(70 + 40) * 2 + 10 * math.pi + 20 * math.pi + shear_length + 160 + 80 + 120 + 20 * math.pi
          + 20 + 2 * math.hypot(10, 20) + 3 * hump_length + 40 * 2 + 60)

    (HERE / "pixels.svg").write_text("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 200">
<rect x="10" y="10" width="192" height="96" fill="none" stroke="black"/><text x="10" y="150">Quán <tspan>Phở</tspan></text></svg>
""", encoding="utf-8")
    truth("pixels.svg", pieces=1, holes=0, area=50.8 * 25.4, length=2 * (50.8 + 25.4), texts=["Quán Phở"])


# --- PDF ------------------------------------------------------------------------------------------

K = 4 * (math.sqrt(2) - 1) / 3


def pdf_circle(x, y, r):
    k = K * r
    return (f"{x + r} {y} m {x + r} {y + k} {x + k} {y + r} {x} {y + r} c {x - k} {y + r} {x - r} {y + k} {x - r} {y} c "
            f"{x - r} {y - k} {x - k} {y - r} {x} {y - r} c {x + k} {y - r} {x + r} {y - k} {x + r} {y} c h\n")


def pdf_circle_truth(r):
    def curve(t):
        quarter = min(3, int(t * 4))
        u = t * 4 - quarter
        s = 1 - u
        x = r * (s**3 + 3 * s * s * u + 3 * s * u * u * K)
        y = r * (3 * s * s * u * K + 3 * s * u * u + u**3)
        for _ in range(quarter):
            x, y = -y, x
        return x, y

    return measure(curve)


def pdf_content():
    mm = 72 / 25.4
    steps = f"0.9 g 0 0 595 842 re f\n{mm} 0 0 {mm} 0 0 cm 0.1 w 1 0 0 RG\n"
    steps += "10 10 80 50 re S\n" + pdf_circle(50, 35, 10) + "S\n"
    steps += "q 1 0 0 1 100 10 cm 0 0 1 rg 0 0 40 40 re 10 10 20 20 re f* Q\n"
    steps += "q 0.866025403784 0.5 -0.5 0.866025403784 20 100 cm /F1 Do Q\nq 1 0 0 1 100 200 cm /F1 Do Q\n"
    steps += "q 150 100 30 30 re W n 0 g 155 105 20 20 re f 500 500 5 5 re f Q\n"
    steps += "/OC /L1 BDC 0 0 m 200 200 l S EMC\n/OC /L2 BDC 160 200 m 190 200 l 175 220 l s EMC\n"
    steps += "BT /T1 12 Tf 10 250 Td (QUAN) Tj [(CA) -20 (PHE)] TJ ET\n"
    steps += "BI /W 1 /H 1 /BPC 8 /CS /G ID \x80 EI\n"
    return steps.encode("latin-1")


FORM = b"0 0 m 20 0 l 20 10 l h S"


def pdf_objects(packed):
    def stream(extra, data):
        if packed:
            data = zlib.compress(data)
            extra += " /Filter /FlateDecode"
        return f"<< {extra} /Length {len(data)} >>\nstream\n".encode() + data + b"\nendstream"

    return {
        1: b"<< /Type /Catalog /Pages 2 0 R /OCProperties << /OCGs [8 0 R 9 0 R] /D << /OFF [8 0 R] >> >> >>",
        2: b"<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 595 842] /Resources 7 0 R >>",
        3: b"<< /Type /Page /Parent 2 0 R /Contents [4 0 R] >>",
        4: stream("", pdf_content()),
        5: stream("/Type /XObject /Subtype /Form /BBox [0 0 50 50] /Matrix [1 0 0 1 10 0]", FORM),
        6: b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        7: b"<< /XObject << /F1 5 0 R >> /Font << /T1 6 0 R >> /Properties << /L1 8 0 R /L2 9 0 R >> >>",
        8: b"<< /Type /OCG /Name (Ghi chu) >>",
        9: b"<< /Type /OCG /Name (Vien) >>",
    }


def pdfs():
    objects = pdf_objects(False)
    out, places = bytearray(b"%PDF-1.5\n%\xe2\xe3\xcf\xd3\n"), {}
    for number, body in objects.items():
        places[number] = len(out)
        out += f"{number} 0 obj\n".encode() + body + b"\nendobj\n"
    start = len(out)
    out += f"xref\n0 {len(objects) + 1}\n0000000000 65535 f \n".encode()
    for number in objects:
        out += f"{places[number]:010d} 00000 n \n".encode()
    out += f"trailer\n<< /Size {len(objects) + 1} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n".encode()
    (HERE / "plain.pdf").write_bytes(out)

    # The same page as modern programs save it: packed streams, objects inside a stream, a packed table.
    objects = pdf_objects(True)
    inside = [n for n in objects if b"stream" not in objects[n]]
    out, places = bytearray(b"%PDF-1.5\n%\xe2\xe3\xcf\xd3\n"), {}
    for number in objects:
        if number not in inside:
            places[number] = len(out)
            out += f"{number} 0 obj\n".encode() + objects[number] + b"\nendobj\n"
    index, body = "", b""
    for number in inside:
        index += f"{number} {len(body)} "
        body += objects[number] + b"\n"
    data = zlib.compress(index.encode() + body)
    places[10] = len(out)
    out += (f"10 0 obj\n<< /Type /ObjStm /N {len(inside)} /First {len(index)} /Filter /FlateDecode /Length {len(data)} >>\nstream\n").encode()
    out += data + b"\nendstream\nendobj\n"
    places[11] = len(out)
    rows = bytes([0, 0, 0, 0, 255])
    for number in range(1, 12):
        rows += bytes([2]) + (10).to_bytes(3, "big") + bytes([inside.index(number)]) if number in inside \
            else bytes([1]) + places[number].to_bytes(3, "big") + bytes([0])
    data = zlib.compress(rows)
    out += (f"11 0 obj\n<< /Type /XRef /Size 12 /W [1 3 1] /Root 1 0 R /Filter /FlateDecode /Length {len(data)} >>\nstream\n").encode()
    out += data + f"\nendstream\nendobj\nstartxref\n{places[11]}\n%%EOF\n".encode()
    (HERE / "packed.pdf").write_bytes(out)

    circle = pdf_circle_truth(10)
    for name in ("plain.pdf", "packed.pdf"):
        truth(name, pieces=6, holes=2,
              area=80 * 50 - circle[0] + 1600 - 400 + 100 * 2 + 400 + 300,
              length=260 + circle[1] + 160 + 80 + 2 * (30 + math.hypot(20, 10)) + 80 + 30 + 2 * math.hypot(15, 20),
              texts=["QUAN CAPHE"])


if __name__ == "__main__":
    flange(), blocks(), curves(), broken(), hatches(), sizes(), layers(), repeats(), old(), old_blocks(), svgs(), pdfs()
    (HERE / "truth.json").write_text(json.dumps(TRUTH, ensure_ascii=False, indent=1, sort_keys=True) + "\n", encoding="utf-8")
