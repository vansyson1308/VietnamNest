#!/usr/bin/env python3
"""Writes drawings with the faults customers' files really have, and Rough/truth.json.

The truth is what a worker sees on the customer's screen, from closed formulas. A file marked clean must be read
exactly and without a doubt. Of any other, the app may get the shape wrong only when it says so.
Run from this folder: python3 rough.py
"""
import json
import math
from pathlib import Path

import generate
from generate import Dxf, hatch, measure, pdf_circle, spline

OUT = Path(__file__).parent / "Rough"
generate.HERE = OUT
TRUTH = {}
PI = math.pi
PLATE = dict(pieces=1, holes=1, area=20000 - 400 * PI)
FULL = dict(pieces=1, holes=0, area=20000)


def truth(name, values, clean=False):
    assert name not in TRUTH, name
    TRUTH[name] = dict(values, clean=clean)


def plate(d, x=0, y=0, layer="0"):
    return [d.rectangle(x, y, 200, 100, layer), d.circle(x + 100, y + 50, 20, layer)]


def raw(d, kind, layer="0", *pairs, extra=()):
    return d.entity(kind, layer, [(None, list(pairs))], extra)


def dxf(name, build, values, clean=False, **options):
    d = Dxf(**options)
    build(d)
    d.save(name + ".dxf")
    truth(name + ".dxf", values, clean)


# --- DXF: lines -----------------------------------------------------------------------------------


def dxf_lines():
    def gap(size):
        return lambda d: d.add(d.line(0, size, 0, 100), d.line(0, 100, 200, 100), d.line(200, 100, 200, 0),
                               d.line(200, 0, 0, 0), d.circle(100, 50, 20))

    dxf("gap-0.15", gap(0.15), PLATE, True)
    dxf("gap-0.8", gap(0.8), PLATE)
    dxf("gap-side-missing", lambda d: d.add(*plate(d), d.polyline([(20, 20), (40, 20), (40, 40), (20, 40)], False)),
        dict(pieces=1, holes=2, area=PLATE["area"] - 400))
    dxf("hole-three-times", lambda d: d.add(*plate(d), d.circle(100, 50, 20), d.circle(100, 50, 20)), PLATE, True)
    dxf("hole-in-two-colors", lambda d: d.add(*plate(d), d.circle(100, 50, 20, extra=[(62, 1)])), PLATE, True)
    dxf("plate-drawn-again-0.03-off", lambda d: d.add(*plate(d), *plate(d, 0.03, 0.03)), PLATE)
    dxf("plate-drawn-again-0.5-off", lambda d: d.add(*plate(d), *plate(d, 0.5, 0)), PLATE)
    dxf("hole-again-as-arcs", lambda d: d.add(*plate(d), d.arc(100, 50, 20, 10, 190), d.arc(100, 50, 20, 190, 10)),
        PLATE, True)
    dxf("sides-overlap", lambda d: d.add(d.line(0, 0, 150, 0), d.line(50, 0, 200, 0), d.line(200, 0, 200, 100),
                                         d.line(200, 100, 0, 100), d.line(0, 100, 0, 0), d.line(0, 60, 0, 30),
                                         d.circle(100, 50, 20)), PLATE, True)
    dxf("no-closed-flag", lambda d: d.add(
        d.polyline([(0, 0), (200, 0), (200, 100), (0, 100), (0, 0)], False), d.circle(100, 50, 20)), PLATE, True)
    dxf("repeated-corners", lambda d: d.add(
        d.polyline([(0, 0), (0, 0), (200, 0), (200, 0), (200, 100), (0, 100), (0, 0)]), d.circle(100, 50, 20)),
        PLATE, True)
    dxf("circle-of-two-bulges", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.polyline([(80, 50, 1), (120, 50, 1)])),
        PLATE, True)
    dxf("bow-tie", lambda d: d.add(d.polyline([(0, 0), (100, 100), (100, 0), (0, 100)])),
        dict(pieces=2, holes=0, area=5000))
    dxf("hole-over-the-edge", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.circle(200, 50, 20)),
        dict(pieces=1, holes=0, area=20000 - 200 * PI))
    dxf("plates-overlap-at-equal-height", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.rectangle(150, 0, 200, 100)),
        dict(pieces=1, holes=0, area=35000))
    dxf("hole-touches-the-edge", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.circle(100, 20, 20)), PLATE)
    dxf("notch-drawn-as-a-rectangle", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.rectangle(80, 70, 40, 30)),
        dict(pieces=1, holes=0, area=18800))
    dxf("island-in-the-hole", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.circle(100, 50, 40), d.circle(100, 50, 20)),
        dict(pieces=2, holes=1, area=20000 - 1600 * PI + 400 * PI), True)
    dxf("a4-frame", lambda d: d.add(*plate(d, 50, 50), d.rectangle(0, 0, 297, 210)), PLATE)
    dxf("title-block", lambda d: d.add(*plate(d, 50, 80), d.rectangle(0, 0, 297, 210), d.rectangle(200, 0, 97, 30),
                                       d.line(200, 15, 297, 15)), PLATE)
    dxf("two-plates-touch", lambda d: d.add(d.rectangle(0, 0, 100, 100), d.rectangle(100, 0, 100, 100)),
        dict(pieces=2, holes=0, area=20000))
    dxf("line-through-the-plate", lambda d: d.add(*plate(d), d.line(0, 50, 200, 50)), PLATE)
    dxf("line-end-past-the-corner", lambda d: d.add(
        d.line(-3, 0, 203, 0), d.line(200, -3, 200, 103), d.line(203, 100, -3, 100), d.line(0, 103, 0, -3),
        d.circle(100, 50, 20)), PLATE)
    dxf("outline-of-a-thin-line", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.rectangle(0.1, 0.1, 199.8, 99.8)),
        FULL)
    dxf("far-from-zero", lambda d: d.add(*plate(d, 5_000_000, 2_000_000)), PLATE, True)
    dxf("speck-far-away", lambda d: d.add(*plate(d), d.line(90_000, 0, 90_005, 0)), PLATE)
    dxf("lines-at-other-heights", lambda d: d.add(
        d.entity("LINE", "0", [("AcDbLine", [(10, 0), (20, 0), (30, 5), (11, 200), (21, 0), (31, 9)])]),
        d.line(200, 0, 200, 100), d.line(200, 100, 0, 100), d.line(0, 100, 0, 0), d.circle(100, 50, 20)), PLATE, True)
    dxf("arc-across-zero", lambda d: d.add(d.arc(0, 0, 50, 270, 90), d.line(0, 50, 0, -50)),
        dict(pieces=1, holes=0, area=1250 * PI), True)


# --- DXF: blocks, planes, layers, units -----------------------------------------------------------


def dxf_places():
    # A quarter disc with a hole off its middle, so that a wrong mirror or turn shows.
    def corner(d, layer="0"):
        return [d.line(0, 0, 60, 0, layer), d.arc(0, 0, 60, 0, 90, layer), d.line(0, 60, 0, 0, layer),
                d.circle(20, 15, 6, layer)]

    quarter = 900 * PI - 36 * PI

    def nested(d):
        d.blocks.append(("goc", (0, 0), corner(d)))
        d.blocks.append(("doi", (0, 0), [d.insert("goc", 0, 0), d.insert("goc", -10, 0, -1, 1)]))
        d.add(d.insert("doi", 0, 0), d.insert("doi", 300, 0, 1, -1, 30), d.insert("doi", 600, 0, -2, -2))

    dxf("blocks-in-blocks-mirrored", nested, dict(pieces=6, holes=6, area=quarter * (4 + 8)), True)

    def stretched(d):
        d.blocks.append(("tam", (100, 50), plate(d)))
        d.add(d.insert("tam", 0, 0, 2, 0.5, 15))

    dxf("block-stretched", stretched, PLATE, True)

    def off_insert(d):
        d.layers.update({"AN": (-3, 0), "CAT": (1, 0)})
        d.blocks.append(("lo", (0, 0), [d.circle(0, 0, 5), d.circle(30, 0, 5, "CAT")]))
        d.add(*plate(d), d.insert("lo", 20, 20, layer="AN"))

    dxf("block-on-a-layer-off", off_insert, dict(pieces=1, holes=2, area=PLATE["area"] - 25 * PI), True)

    def hidden(flags):
        def build(d):
            d.layers["CU"] = flags
            d.add(*plate(d), d.circle(30, 30, 10, "CU"))
        return build

    dxf("old-hole-on-a-layer-off", hidden((-3, 0)), PLATE, True)
    dxf("old-hole-on-a-frozen-layer", hidden((3, 1)), PLATE, True)
    dxf("hole-on-a-locked-layer", hidden((3, 4)), dict(pieces=1, holes=2, area=PLATE["area"] - 100 * PI), True)
    dxf("hole-on-defpoints", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.circle(100, 50, 20, "Defpoints")), PLATE)
    dxf("invisible-hole", lambda d: d.add(*plate(d), d.circle(30, 30, 10, extra=[(60, 1)])), PLATE, True)
    dxf("outline-on-layer-tam", lambda d: d.add(d.rectangle(0, 0, 200, 100, "TẤM 3 LY"), d.circle(100, 50, 20, "LỖ")),
        PLATE)
    dxf("outline-on-layer-khung", lambda d: d.add(d.rectangle(0, 0, 200, 100, "Khung"), d.circle(100, 50, 20, "CAT")),
        PLATE)
    dxf("hole-on-layer-khac", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.circle(100, 50, 20, "KHAC")), FULL)
    dxf("center-lines", lambda d: d.add(*plate(d), d.line(70, 50, 130, 50, extra=[(6, "CENTER")]),
                                        d.line(100, 20, 100, 80, extra=[(6, "CENTER")])), PLATE, True)

    def behind(d):
        d.add(d.entity("LWPOLYLINE", "0", [("AcDbPolyline", [
            (90, 4), (70, 1), (10, 0), (20, 0), (42, 0.2), (10, -200), (20, 0), (10, -200), (20, 100), (10, 0),
            (20, 100), (210, 0), (220, 0), (230, -1)])]), d.circle(-100, 50, 20, normal=-1))

    # A bulge of 0.2 on a side of 200: the sector less the triangle, seen from behind it still bulges outwards
    # or inwards just as in the plane it was drawn in.
    angle = 4 * math.atan(0.2)
    radius = 100 / math.sin(angle / 2)
    bow = radius**2 / 2 * (angle - math.sin(angle))
    dxf("drawn-from-behind", behind, dict(pieces=1, holes=1, area=20000 - bow - 400 * PI), True)

    def block_behind(d):
        d.blocks.append(("goc", (0, 0), corner(d)))
        d.add(d.entity("INSERT", "0", [("AcDbBlockReference", [
            (2, "goc"), (10, -50), (20, 0), (30, 0), (41, 1), (42, 1), (43, 1), (50, 30), (210, 0), (220, 0),
            (230, -1)])]))

    dxf("block-from-behind", block_behind, dict(pieces=1, holes=1, area=quarter), True)

    def small(d):
        k = 1 / 25.4
        d.add(d.rectangle(0, 0, 200 * k, 100 * k), d.circle(100 * k, 50 * k, 20 * k))

    dxf("inch", small, PLATE, units=1)
    dxf("inch-not-said", small, PLATE, units=None)
    dxf("centimeters", lambda d: d.add(d.rectangle(0, 0, 20, 10), d.circle(10, 5, 2)), PLATE, units=5)
    dxf("meters", lambda d: d.add(d.rectangle(0, 0, 0.2, 0.1), d.circle(0.1, 0.05, 0.02)), PLATE, units=6)
    # The saved file names the block a paper space object belongs to; a simple program only flags it.
    dxf("paper-space-flagged-only", lambda d: d.add(*plate(d), d.rectangle(0, 0, 297, 210, extra=[(67, 1)])), PLATE)
    dxf("paper-space-too", lambda d: d.add(*plate(d), d.rectangle(0, 0, 297, 210, extra=[(67, 1), (330, "PAPER")])),
        PLATE, True)
    path = OUT / "paper-space-too.dxf"
    text = path.read_text(encoding="utf-8")
    at = text.index("BLOCK_RECORD\n", text.index("*Model_Space"))
    handle = text[at:].split("\n")[2]
    path.write_text(text.replace("330\nPAPER\n", f"330\n{handle}\n"), encoding="utf-8", newline="\n")
    dxf("only-paper-space", lambda d: d.add(d.rectangle(0, 0, 200, 100, extra=[(67, 1)]),
                                            d.circle(100, 50, 20, extra=[(67, 1)])), PLATE)

    def outside(d):
        d.blocks.append(("KHACH", (0, 0), []))
        d.add(*plate(d), d.insert("KHACH", 0, 0))

    dxf("xref", outside, PLATE)
    path = OUT / "xref.dxf"
    text = path.read_text(encoding="utf-8")
    at = text.index("BLOCK\n", text.index("*Paper_Space", text.index("BLOCKS\n")))
    at = text.index("KHACH", at)
    head, tail = text[:at], text[at:].replace(" 70\n0\n", " 70\n4\n", 1).replace("  1\n\n", "  1\nlo-khach.dxf\n", 1)
    path.write_text(head + tail, encoding="utf-8", newline="\n")
    TRUTH["xref.dxf"]["told"] = True


# --- DXF: curves and things that are not lines ----------------------------------------------------


def dxf_things():
    def oval(t):
        return 60 * math.cos(2 * PI * t), 25 * math.sin(2 * PI * t)

    def ellipse(d, *ends, normal=1):
        return d.entity("ELLIPSE", "0", [("AcDbEllipse", [
            (10, 0), (20, 0), (30, 0), (11, 60), (21, 0), (31, 0), (210, 0), (220, 0), (230, normal), (40, 25 / 60),
            (41, ends[0]), (42, ends[1])])])

    dxf("half-ellipse", lambda d: d.add(ellipse(d, 0, PI), d.line(-60, 0, 60, 0)),
        dict(pieces=1, holes=0, area=750 * PI), True)
    dxf("half-ellipse-from-behind", lambda d: d.add(ellipse(d, 0, PI / 2, normal=-1), d.line(0, 0, 60, 0),
                                                    d.line(0, 0, 0, -25)), dict(pieces=1, holes=0, area=375 * PI), True)

    def fitted(d):
        points = [(50 * math.cos(2 * PI * i / 12), 50 * math.sin(2 * PI * i / 12)) for i in range(13)]
        body = [(70, 1032), (71, 3), (72, 0), (73, 0), (74, len(points)), (44, 1e-10)]
        for x, y in points:
            body += [(11, x), (21, y), (31, 0)]
        d.add(d.entity("SPLINE", "0", [("AcDbSpline", body)]))

    dxf("spline-by-fit-points", fitted, dict(pieces=1, holes=0, area=2500 * PI))

    def periodic(d):
        # A closed cubic whose ends meet smoothly, as Rhino and Corel write it.
        n = 8
        controls = [(40 * math.cos(2 * PI * i / n), 40 * math.sin(2 * PI * i / n), 1) for i in range(n + 3)]
        d.add(spline(d, 3, controls, [float(i - 3) for i in range(n + 7)], 11))

    def cubic(t):
        n = 8
        at = [(40 * math.cos(2 * PI * i / n), 40 * math.sin(2 * PI * i / n)) for i in range(n + 3)]
        i = min(n - 1, int(t * n))
        u = t * n - i
        w = [(1 - u)**3 / 6, (3 * u**3 - 6 * u * u + 4) / 6, (-3 * u**3 + 3 * u * u + 3 * u + 1) / 6, u**3 / 6]
        return tuple(sum(w[k] * at[i + k][axis] for k in range(4)) for axis in (0, 1))

    dxf("spline-without-clamped-ends", periodic, dict(pieces=1, holes=0, area=measure(cubic)[0]), True)

    def wide(d):
        d.add(d.entity("LWPOLYLINE", "0", [("AcDbPolyline", [
            (90, 4), (70, 1), (43, 5), (10, 0), (20, 0), (10, 200), (20, 0), (10, 200), (20, 100), (10, 0), (20, 100)])]))

    dxf("wide-polyline", wide, dict(pieces=1, holes=1, area=205 * 105 - 195 * 95))

    def donut(d):
        d.add(d.rectangle(0, 0, 200, 100), d.entity("LWPOLYLINE", "0", [("AcDbPolyline", [
            (90, 2), (70, 1), (43, 10), (10, 85), (20, 50), (42, 1), (10, 115), (20, 50), (42, 1)])]))

    dxf("donut", donut, PLATE)

    square = [(72, 0), (73, 1), (93, 4), (10, 0), (20, 0), (10, 200), (20, 0), (10, 200), (20, 100), (10, 0), (20, 100)]
    round_edge = [(93, 1), (72, 2), (10, 100), (20, 50), (40, 20), (50, 0), (51, 360), (73, 1)]
    oval_edge = [(93, 1), (72, 3), (10, 100), (20, 50), (11, 30), (21, 0), (40, 0.5), (50, 0), (51, 360), (73, 1)]

    def filled(d, *loops):
        pairs = [pair for flag, loop in loops for pair in [(92, flag), *loop, (97, 0)]]
        entity = hatch(d, pairs)
        return [(91, len(loops)) if pair == (91, 1) else pair for pair in entity]

    dxf("hatch-with-a-hole", lambda d: d.add(filled(d, (3, square), (17, round_edge))), PLATE)
    dxf("hatch-over-the-lines", lambda d: d.add(*plate(d), filled(d, (3, square), (17, round_edge))), PLATE, True)
    dxf("hatch-with-an-oval-hole", lambda d: d.add(filled(d, (3, square), (17, oval_edge))),
        dict(pieces=1, holes=1, area=20000 - 450 * PI))
    dxf("filled-solid", lambda d: d.add(raw(d, "SOLID", "0", (100, "AcDbTrace"), (10, 0), (20, 0), (30, 0), (11, 200),
                                            (21, 0), (31, 0), (12, 0), (22, 100), (32, 0), (13, 200), (23, 100),
                                            (33, 0))), FULL, True)

    def with_text(d):
        d.add(*plate(d), d.text("A12", 20, 20))

    dxf("text-not-outlined", with_text, PLATE)
    TRUTH["text-not-outlined.dxf"]["told"] = True
    dxf("paragraph", lambda d: d.add(*plate(d), d.entity("MTEXT", "0", [("AcDbMText", [
        (10, 10), (20, 90), (30, 0), (40, 5), (41, 100), (71, 1), (72, 5), (1, "{\\fArial|b0;S\\U+1ED1 l\\U+01B0\\U+1EE3ng 10}")])])),
        PLATE)
    TRUTH["paragraph.dxf"]["told"] = True
    dxf("dimensions", lambda d: d.add(*plate(d), d.entity("DIMENSION", "0", [
        ("AcDbDimension", [(10, 200), (20, -20), (30, 0), (11, 100), (21, -18), (31, 0), (70, 32), (1, ""), (3, "Standard")]),
        ("AcDbAlignedDimension", [(13, 0), (23, 0), (33, 0), (14, 200), (24, 0), (34, 0)]),
        ("AcDbRotatedDimension", [])])), PLATE, True)
    dxf("dimensions-in-pieces", lambda d: d.add(
        *plate(d), d.line(0, -5, 0, -25), d.line(200, -5, 200, -25), d.line(0, -20, 200, -20),
        d.text("200", 90, -18)), PLATE)

    def told(name, *entities):
        """The part also needs a hole that is drawn as something the app cannot turn into lines."""
        dxf(name, lambda d: d.add(d.rectangle(0, 0, 200, 100), *[make(d) for make in entities]), PLATE)
        TRUTH[name + ".dxf"]["told"] = True

    told("region", lambda d: d.entity("REGION", "0", [("AcDbModelerGeometry", [(70, 1), (1, "ng mjnk lkj")])]))
    told("3d-solid", lambda d: d.entity("3DSOLID", "0", [("AcDbModelerGeometry", [(70, 1), (1, "ng mjnk lkj")]),
                                                         ("AcDb3dSolid", [(350, "0")])]))
    told("3d-face", lambda d: raw(d, "3DFACE", "0", (100, "AcDbFace"), (10, 80), (20, 30), (30, 0), (11, 120), (21, 30),
                                  (31, 0), (12, 120), (22, 70), (32, 0), (13, 80), (23, 70), (33, 0)))
    told("proxy", lambda d: d.entity("ACAD_PROXY_ENTITY", "0", [("AcDbProxyEntity", [(90, 498), (91, 500), (95, 1)])]))
    told("unknown-object", lambda d: d.entity("AEC_WALL", "0", [("AecDbWall", [(90, 2)])]))
    told("double-line", lambda d: d.entity("MLINE", "0", [("AcDbMline", [
        (2, "STANDARD"), (340, "0"), (40, 5), (70, 0), (71, 1), (72, 2), (73, 2), (10, 20), (20, 50), (30, 0), (210, 0),
        (220, 0), (230, 1), (11, 20), (21, 50), (31, 0), (12, 1), (22, 0), (32, 0), (13, 0), (23, 1), (33, 0), (74, 2),
        (41, 0), (41, 0), (75, 0), (74, 2), (41, -5), (41, 0), (75, 0), (11, 180), (21, 50), (31, 0), (12, 1), (22, 0),
        (32, 0), (13, 0), (23, 1), (33, 0), (74, 2), (41, 0), (41, 0), (75, 0), (74, 2), (41, -5), (41, 0), (75, 0)])]))
    told("picture", lambda d: d.entity("IMAGE", "0", [("AcDbRasterImage", [
        (90, 0), (10, 80), (20, 30), (30, 0), (11, 0.1), (21, 0), (31, 0), (12, 0), (22, 0.1), (32, 0), (13, 400),
        (23, 400), (340, "0"), (70, 7), (280, 0), (281, 50), (282, 50), (283, 0)])]))
    dxf("leader-and-point", lambda d: d.add(*plate(d), raw(d, "LEADER", "0", (100, "AcDbLeader"), (3, "Standard"), (71, 1),
                                                           (72, 0), (73, 3), (74, 0), (75, 0), (40, 0), (41, 0), (76, 2),
                                                           (10, 120), (20, 50), (30, 0), (10, 250), (20, 90), (30, 0)),
                                            raw(d, "POINT", "0", (100, "AcDbPoint"), (10, 100), (20, 50), (30, 0))),
        PLATE, True)

    def label(d):
        d.blocks.append(("TEN", (0, 0), [raw(d, "ATTDEF", "0", (100, "AcDbText"), (10, 0), (20, 0), (30, 0), (40, 5), (1, "X"),
                                             (100, "AcDbAttributeDefinition"), (3, "Ten"), (2, "TEN"), (70, 0))]))
        insert = d.insert("TEN", 20, 20)
        insert.insert(-1, (66, 1))
        d.add(*plate(d), insert, d.entity("ATTRIB", "0", [("AcDbText", [(10, 20), (20, 20), (30, 0), (40, 5), (1, "P-07")]),
                                                          ("AcDbAttribute", [(2, "TEN"), (70, 0)])]), raw(d, "SEQEND"))

    dxf("block-with-a-name-in-it", label, PLATE)


def dxf_old():
    """R12 files: polylines smoothed by PEDIT, and three ways old programs write them."""
    def vertex(x, y, flags=0, bulge=0.0):
        return [(0, "VERTEX"), (8, "0"), (10, x), (20, y), (30, 0), (70, flags), (42, bulge)]

    def write(name, pairs, newline="\n", encoding="utf-8"):
        text = "".join(f"{code:>3}\n{value}\n" for code, value in
                       [(0, "SECTION"), (2, "ENTITIES"), *pairs, (0, "ENDSEC"), (0, "EOF")])
        (OUT / name).write_bytes(text.replace("\n", newline).encode(encoding))

    def ring(flags, vertices):
        return [(0, "POLYLINE"), (8, "0"), (66, 1), (10, 0), (20, 0), (30, 0), (70, flags), *sum(vertices, []),
                (0, "SEQEND"), (8, "0")]

    # Fit curve: arcs through the corners, each corner followed by one vertex the command made.
    bend = math.tan(PI / 16)
    places = [(50 * math.cos(PI * i / 4), 50 * math.sin(PI * i / 4)) for i in range(8)]
    fit = [vertex(x, y, 1 if i % 2 else 0, bend) for i, (x, y) in enumerate(places)]
    write("r12-fit-curve.dxf", ring(3, fit))
    truth("r12-fit-curve.dxf", dict(pieces=1, holes=0, area=2500 * PI), True)

    # Spline curve: the frame stays in the file, flagged 16, and must not be drawn.
    frame = [vertex(x, y, 16) for x, y in ((-80, -80), (80, -80), (80, 80), (-80, 80))]
    steps = [(60 * math.cos(2 * PI * i / 64), 60 * math.sin(2 * PI * i / 64)) for i in range(64)]
    write("r12-spline-curve.dxf", ring(5, frame + [vertex(x, y, 8) for x, y in steps]))
    truth("r12-spline-curve.dxf", dict(pieces=1, holes=0, area=32 * 3600 * math.sin(2 * PI / 64)), True)

    square = [(0, 0), (200, 0), (200, 100), (0, 100)]
    write("r12-3d-polyline.dxf", ring(9, [vertex(x, y, 32) for x, y in square]))
    truth("r12-3d-polyline.dxf", FULL, True)
    write("r12-mesh.dxf", ring(1, [vertex(x, y) for x, y in square])
          + [(0, "POLYLINE"), (8, "0"), (66, 1), (10, 0), (20, 0), (30, 0), (70, 16), (71, 2), (72, 2)]
          + sum([vertex(x, y, 64) for x, y in ((80, 30), (120, 30), (80, 70), (120, 70))], []) + [(0, "SEQEND"), (8, "0")])
    truth("r12-mesh.dxf", dict(PLATE, told=True))

    circle = [(0, "CIRCLE"), (8, "0"), (10, 100), (20, 50), (30, 0), (40, 20)]
    sides = ring(1, [vertex(x, y) for x, y in square]) + circle
    write("windows-line-ends.dxf", sides, "\r\n")
    truth("windows-line-ends.dxf", PLATE, True)
    write("with-a-byte-order-mark.dxf", sides, "\r\n", "utf-8-sig")
    truth("with-a-byte-order-mark.dxf", PLATE, True)
    write("utf-16.dxf", sides, "\r\n", "utf-16")
    truth("utf-16.dxf", PLATE, True)
    lines = [(code, str(value).replace(".", ",")) for code, value in sides]
    halves = [(code, value.replace("200", "200,5") if code == 10 else value) for code, value in lines]
    write("decimal-commas.dxf", halves)
    truth("decimal-commas.dxf", dict(pieces=1, holes=1, area=20050 - 400 * PI))
    named = [(code, "LÔ Đ" if code == 8 else value) for code, value in circle]
    write("old-vietnamese-code-page.dxf", ring(1, [vertex(x, y) for x, y in square]) + named, encoding="cp1258")
    truth("old-vietnamese-code-page.dxf", PLATE, True)
    (OUT / "cut-off-in-the-mail.dxf").write_bytes((OUT / "windows-line-ends.dxf").read_bytes()[:-60])
    truth("cut-off-in-the-mail.dxf", PLATE)


# --- SVG ------------------------------------------------------------------------------------------


def svg(name, body, values, clean=False, head='width="300mm" height="200mm" viewBox="0 0 300 200"', before=""):
    (OUT / (name + ".svg")).write_text(
        f'{before}<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" {head}>\n{body}\n</svg>\n',
        encoding="utf-8", newline="\n")
    truth(name + ".svg", values, clean)


def svgs():
    line = 'fill="none" stroke="red" stroke-width="0.1"'
    both = f'<g {line}><rect width="200" height="100"/><circle cx="100" cy="50" r="20"/></g>'
    xml = '<?xml version="1.0" encoding="UTF-8"?>\n'

    svg("corel", """ <defs>
  <style type="text/css">
   <![CDATA[
    .str0 {stroke:#2B2A29;stroke-width:7.62;stroke-miterlimit:22.9256}
    .fil0 {fill:none}
   ]]>
  </style>
 </defs>
 <g id="Layer_x0020_1">
  <metadata id="CorelCorpID_0Corel-Layer"/>
  <polygon class="fil0 str0" points="0,0 20000,0 20000,10000 0,10000 "/>
  <path class="fil0 str0" d="M10000 3000c1104.57,0 2000,895.43 2000,2000 0,1104.57 -895.43,2000 -2000,2000 -1104.57,0 -2000,-895.43 -2000,-2000 0,-1104.57 895.43,-2000 2000,-2000z"/>
 </g>""", dict(PLATE, area=20000 - bezier_disc(20)), True,
        'xml:space="preserve" width="300mm" height="200mm" version="1.1" viewBox="0 0 30000 20000"',
        xml + '<!DOCTYPE svg PUBLIC "-//W3C//DTD SVG 1.1//EN" "http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd">\n'
        + "<!-- Creator: CorelDRAW X7 -->\n")

    svg("inkscape", """ <sodipodi:namedview id="base" pagecolor="#ffffff"/>
 <g inkscape:label="Vien" inkscape:groupmode="layer" id="layer1" transform="translate(-20,-77)">
  <path style="fill:none;stroke:#000000;stroke-width:0.26458332px" d="m 20,77 h 200 v 100 H 20 Z"/>
  <circle style="opacity:1;fill:none;stroke:#000000;stroke-width:0.1" cx="120" cy="127" r="20"/>
 </g>
 <g inkscape:label="Cu" inkscape:groupmode="layer" id="layer2" style="display:none"><circle cx="30" cy="30" r="10"/></g>""",
        PLATE, True, 'width="300mm" height="200mm" viewBox="0 0 300 200" '
        'xmlns:inkscape="http://www.inkscape.org/namespaces/inkscape" '
        'xmlns:sodipodi="http://sodipodi.sourceforge.net/DTD/sodipodi-0.dtd"', xml)

    k = 72 / 25.4
    svg("illustrator", f"""<style type="text/css">
	.st0{{fill:none;stroke:#E6007E;stroke-width:0.25;stroke-miterlimit:10;}}
	.st1{{fill:none;stroke:#00A0E3;stroke-width:0.25;}}
</style>
<g id="Cat"><rect x="0" class="st0" width="{200 * k:.3f}" height="{100 * k:.3f}"/>
<circle class="st1" cx="{100 * k:.3f}" cy="{50 * k:.3f}" r="{20 * k:.3f}"/></g>""", PLATE, False,
        f'version="1.1" id="Layer_1" x="0px" y="0px" viewBox="0 0 {300 * k:.2f} {200 * k:.2f}" xml:space="preserve"',
        xml + "<!-- Generator: Adobe Illustrator 24.0.1, SVG Export Plug-In . SVG Version: 6.00 Build 0)  -->\n")
    svg("illustrator-for-screens", f"""<defs><style>.cls-1,.cls-2{{fill:none;}}.cls-1{{stroke:#000;}}.cls-2{{stroke:red;}}</style></defs>
<path class="cls-1" d="M.5.5h{200 * k:.3f}v{100 * k:.3f}H.5Z"/><circle class="cls-2" cx="{100 * k + .5:.3f}" cy="{50 * k + .5:.3f}" r="{20 * k:.3f}"/>""",
        PLATE, False, f'viewBox="0 0 {300 * k:.2f} {200 * k:.2f}"')

    svg("packed-arc-flags", f'<g {line}><path d="M0 0h200v100H0z"/><path d="M80 50a20 20 0 0140 0 20 20 0 01-40 0"/></g>',
        PLATE, True)
    svg("use-and-symbol", f"""<defs><circle id="lo" r="10" {line}/><symbol id="tam" viewBox="0 0 10 10"><rect width="10" height="10" {line}/></symbol></defs>
<use xlink:href="#tam" width="100" height="100"/><use href="#lo" x="50" y="50"/><use href="#lo" transform="translate(20 20) scale(.5)"/>""",
        dict(pieces=1, holes=2, area=10000 - 100 * PI - 25 * PI), True)
    svg("filled-both-ways-round", '<path d="M0 0H200V100H0ZM80 30H120V70H80Z"/>', FULL)
    svg("filled-other-way-round", '<path d="M0 0H200V100H0ZM80 30V70H120V30Z"/>', dict(pieces=1, holes=1, area=18400), True)
    svg("filled-even-odd", '<path fill-rule="evenodd" d="M0 0H200V100H0ZM80 30H120V70H80Z"/>',
        dict(pieces=1, holes=1, area=18400), True)
    svg("thick-stroke", '<path d="M20 50H180" fill="none" stroke="black" stroke-width="10"/>'
        '<rect x="0" y="0" width="200" height="100" fill="none" stroke="black" stroke-width="5"/>',
        dict(pieces=2, holes=1, area=205 * 105 - 195 * 95 + 1600))
    svg("clip-cuts-the-plate", f'<clipPath id="c"><rect width="150" height="100"/></clipPath><g clip-path="url(#c)">{both}</g>',
        dict(pieces=1, holes=1, area=15000 - 400 * PI))
    TRUTH["clip-cuts-the-plate.svg"]["told"] = True
    svg("clip-holds-everything", f'<clipPath id="c"><rect x="-1" y="-1" width="300" height="200"/></clipPath>'
        f'<g clip-path="url(#c)">{both}</g>', PLATE, True)
    svg("clip-hides-old-parts", f'<clipPath id="c"><rect width="210" height="110"/></clipPath>'
        f'<g clip-path="url(#c)">{both}<circle cx="260" cy="50" r="20" {line}/></g>', PLATE, True)
    svg("masked", f'<mask id="m"><rect width="150" height="100" fill="white"/></mask><g mask="url(#m)">{both}</g>',
        dict(pieces=1, holes=1, area=15000 - 400 * PI))
    svg("drawing-inside-a-drawing", f'<svg x="10" y="10" width="200" height="100" viewBox="0 0 100 50">'
        f'<g {line}><rect width="100" height="50"/><circle cx="50" cy="25" r="10"/></g></svg>', PLATE, True)
    svg("width-in-percent", both, PLATE, False, 'width="100%" height="100%" viewBox="0 0 300 200"')
    svg("points", both.replace("0.1", "0.3").replace("200", f"{200 * k}").replace('height="100"', f'height="{100 * k}"')
        .replace('cx="100" cy="50" r="20"', f'cx="{100 * k}" cy="{50 * k}" r="{20 * k}"'), PLATE, True,
        f'width="{300 * k}pt" height="{200 * k}pt" viewBox="0 0 {300 * k} {200 * k}"')
    svg("no-view-box", "<g transform='scale(3.7795275590551)'>" + both + "</g>", PLATE, True, 'width="300mm" height="200mm"')
    svg("view-box-of-another-shape", both.replace("200", "100").replace("100\" height=\"100", "100\" height=\"50")
        .replace('cx="100" cy="50" r="20"', 'cx="50" cy="25" r="10"'), PLATE, True,
        'width="200mm" height="300mm" viewBox="0 0 100 100"')
    svg("skewed", f'<g {line} transform="matrix(1 0 0.5 1 10 10) rotate(0, 5, 5) scale(1e0,1)"><rect width="200" height="100"/>'
        '<circle cx="100" cy="50" r="20"/></g>', PLATE, True)
    svg("text", both + '<text x="10" y="90" font-size="8">P-07</text>', dict(PLATE, told=True))
    svg("text-on-layer-off", both + '<text x="10" y="90" display="none">P-07</text>', PLATE, True)
    svg("picture", both + '<image x="10" y="10" width="50" height="50" xlink:href="logo.png"/>', dict(PLATE, told=True))
    svg("two-overlap", f'<rect width="100" height="100"/><rect x="50" y="50" width="100" height="100"/>',
        dict(pieces=1, holes=0, area=17500))
    svg("white-over-black", '<rect width="200" height="100" fill="black"/><circle cx="100" cy="50" r="20" fill="#fff"/>',
        PLATE, True)
    svg("white-page", f'<rect width="300" height="200" fill="#fff"/>{both}', PLATE)
    svg("open-outline-filled", '<path d="M0 0H200V100H0"/><polyline points="80,30 120,30 120,70 80,70" fill="white"/>',
        dict(pieces=1, holes=1, area=18400))
    svg("dashed-fold", both + '<path d="M0 80H200" fill="none" stroke="blue" stroke-width=".2" stroke-dasharray="3 2"/>',
        PLATE, True)
    svg("moves-after-closing", f'<path {line} d="m0 0h200v100h-200zm80 30h40v40h-40zm-60 0h10v10h-10z"/>',
        dict(pieces=1, holes=2, area=20000 - 1600 - 100), True)
    svg("transparent-hole", both + '<circle cx="30" cy="30" r="10" opacity="0"/>', PLATE)
    svg("rings-from-thin-strokes", '<path fill-rule="evenodd" d="M0 0H200V100H0ZM.1.1H199.9V99.9H.1Z"/>', FULL)


def bezier_disc(r):
    """Four cubic curves with Corel's rounded handles."""
    return generate.pdf_circle_truth(r)[0]


# --- PDF ------------------------------------------------------------------------------------------


def pdf(name, pages, values, clean=False, page="", objects=None, catalog=""):
    """pages: the content of each page in millimeters. Objects 20 and up are the caller's."""
    bodies = {1: f"<< /Type /Catalog /Pages 2 0 R {catalog} >>".encode(),
              2: f"<< /Type /Pages /Kids [{' '.join(f'{3 + 2 * i} 0 R' for i in range(len(pages)))}] /Count {len(pages)} >>".encode()}
    page = page or "/MediaBox [0 0 842 595]"
    for i, steps in enumerate(pages):
        data = (f"{72 / 25.4} 0 0 {72 / 25.4} 0 0 cm 0.1 w\n" + steps).encode("latin-1")
        bodies[3 + 2 * i] = (f"<< /Type /Page /Parent 2 0 R {page} /Contents {4 + 2 * i} 0 R "
                             "/Resources << /Font << /T1 20 0 R >> /XObject << /F1 21 0 R /I1 22 0 R >> "
                             "/Properties << /L1 23 0 R >> >> >>").encode()
        bodies[4 + 2 * i] = f"<< /Length {len(data)} >>\nstream\n".encode() + data + b"\nendstream"
    form = b"0 0 20 10 re S"
    bodies.update({
        20: b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        21: f"<< /Type /XObject /Subtype /Form /BBox [-1 -1 50 50] /Matrix [2 0 0 1 10 0] /Length {len(form)} >>\nstream\n".encode()
            + form + b"\nendstream",
        22: b"<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceGray /Length 1 >>\nstream\n\x80\nendstream",
        23: b"<< /Type /OCG /Name (Cu) >>",
        **(objects or {}),
    })
    out, places = bytearray(b"%PDF-1.6\n%\xe2\xe3\xcf\xd3\n"), {}
    for number, body in sorted(bodies.items()):
        places[number] = len(out)
        out += f"{number} 0 obj\n".encode() + body + b"\nendobj\n"
    start, last = len(out), max(bodies)
    out += f"xref\n0 {last + 1}\n0000000000 65535 f \n".encode()
    for number in range(1, last + 1):
        out += (f"{places[number]:010d} 00000 n \n" if number in places else "0000000000 00000 f \n").encode()
    out += f"trailer\n<< /Size {last + 1} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n".encode()
    (OUT / (name + ".pdf")).write_bytes(out)
    truth(name + ".pdf", values, clean)


def pdfs():
    disc = bezier_disc(20)
    part = dict(PLATE, area=20000 - disc)
    both = "0 0 200 100 re S\n" + pdf_circle(100, 50, 20) + "S\n"
    pdf("one-page", [both], part, True)
    pdf("three-pages", [both, "0 0 50 50 re S", "0 0 60 60 re S"], dict(part, told=True))
    pdf("form-stretched", [both + "q 1 0 0 1 0 10 cm /F1 Do Q q 0 1 -1 0 250 20 cm /F1 Do Q"],
        dict(pieces=2, holes=2, area=20000 - disc - 400 + 400))
    pdf("clip-cuts-the-plate", ["q 0 0 150 100 re W n " + both + "Q"], dict(part, area=15000 - disc, told=True))
    pdf("clip-round-everything", ["q 0 0 250 150 re W n " + both + "Q"], part, True)
    pdf("text", [both + "BT /T1 12 Tf 10 20 Td (P-07) Tj ET"], dict(part, told=True))
    pdf("picture", [both + "q 50 0 0 50 10 10 cm /I1 Do Q"], dict(part, told=True))
    pdf("user-unit", [both.replace("200 100", "100 50").replace(pdf_circle(100, 50, 20), pdf_circle(50, 25, 10))], part, False,
        "/MediaBox [0 0 842 595] /UserUnit 2")
    pdf("old-hole-on-a-layer-off", [both + "/OC /L1 BDC 20 20 10 10 re S EMC"], part, True,
        catalog="/OCProperties << /OCGs [23 0 R] /D << /OFF [23 0 R] >> >>")
    pdf("page-turned", [both], part, True, "/MediaBox [0 0 842 595] /Rotate 90")
    pdf("page-cropped", [both], part, True, "/MediaBox [-50 -50 900 700] /CropBox [-10 -10 800 400]")
    pdf("filled-and-stroked", ["0.8 g " + both.replace(" S\n", " B\n").replace("\nS\n", "\nB\n")], part, True)
    pdf("white-page", ["1 g 0 0 297 209.9 re f\n" + both], part, True)
    pdf("thick-stroke", ["8 w 0 0 200 100 re S"], dict(pieces=1, holes=1, area=208 * 108 - 192 * 92))
    pdf("sizes-below-zero", ["200 100 -200 -100 re S\n" + pdf_circle(100, 50, 20) + "S"], part, True)
    pdf("short-curves", ["0 0 m 200 0 l 200 100 l 0 100 l s\n100 50 m 120 50 120 70 v 120 90 100 50 y h S"],
        dict(pieces=1, holes=1, area=20000 - short_curves()))
    pdf("corner-left-open", ["0 0 m 200 0 l 200 100 l 0 100 l 0 2 l S\n" + pdf_circle(100, 50, 20) + "S"], part)


def short_curves():
    """A v curve, whose first handle is its start, then a y curve, whose last handle is its end."""
    def bezier(p, t):
        s = 1 - t
        return tuple(s**3 * p[0][i] + 3 * s * s * t * p[1][i] + 3 * s * t * t * p[2][i] + t**3 * p[3][i] for i in (0, 1))

    first = [(100, 50), (100, 50), (120, 50), (120, 70)]
    second = [(120, 70), (120, 90), (100, 50), (100, 50)]
    return measure(lambda t: bezier(first, t * 2) if t < 0.5 else bezier(second, t * 2 - 1))[0]


# --- A second look: rarer habits -------------------------------------------------------------------


def rarer():
    bulge = math.tan(math.radians(67.5))
    dxf("arc-of-270-degrees", lambda d: d.add(d.polyline([(0, 0, bulge), (100, 0)])),
        dict(pieces=1, holes=0, area=2500 * (1.5 * PI + 1)), True)
    dxf("hole-of-three-loose-arcs", lambda d: d.add(d.rectangle(0, 0, 200, 100), *[
        d.arc(100, 50, 20, 120 * i + 0.1, 120 * (i + 1) - 0.1) for i in range(3)]), PLATE, True)
    dxf("block-that-is-not-there", lambda d: d.add(*plate(d), d.insert("KHONGCO", 50, 50)), PLATE)
    dxf("trace", lambda d: d.add(d.rectangle(0, 0, 200, 100), raw(
        d, "TRACE", "0", (100, "AcDbTrace"), (10, 80), (20, 30), (30, 0), (11, 120), (21, 30), (31, 0), (12, 80),
        (22, 70), (32, 0), (13, 120), (23, 70), (33, 0))), dict(pieces=1, holes=1, area=18400))
    dxf("polyline-of-one-point", lambda d: d.add(*plate(d), d.polyline([(20, 20)], False)), PLATE)
    dxf("everything-on-layer-khac", lambda d: d.add(*plate(d, layer="KHAC")), PLATE)
    dxf("part-inside-the-hole-of-another", lambda d: d.add(
        d.rectangle(0, 0, 200, 100), d.rectangle(50, 10, 100, 80), d.rectangle(70, 20, 60, 60), d.circle(100, 50, 20)),
        dict(pieces=2, holes=2, area=20000 - 8000 + 3600 - 400 * PI))
    dxf("same-hole-slightly-larger", lambda d: d.add(*plate(d), d.circle(100, 50, 20.1)), PLATE)
    dxf("hole-in-an-unlisted-line-style", lambda d: d.add(*plate(d), d.circle(30, 50, 10, extra=[(6, "HIDDEN")])),
        dict(pieces=1, holes=2, area=PLATE["area"] - 100 * PI), True)
    dxf("construction-lines", lambda d: d.add(*plate(d), d.line(-500, 50, 700, 50, "Duong phu"),
                                              d.line(100, -300, 100, 400, "Duong phu")), PLATE)

    line = 'fill="none" stroke="red" stroke-width="0.1"'
    both = f'<g {line}><rect width="200" height="100"/><circle cx="100" cy="50" r="20"/></g>'
    svg("view-box-starts-elsewhere", both, PLATE, True, 'width="300mm" height="200mm" viewBox="-10 -10 300 200"')
    svg("rounded-corners-and-ellipse", f'<g {line}><rect width="200" height="100" rx="10"/>'
        '<ellipse cx="100" cy="50" rx="30" ry="20" transform="rotate(25 100 50)"/></g>',
        dict(pieces=1, holes=1, area=20000 - (4 - PI) * 100 - 600 * PI), True)
    svg("arc-without-a-radius", f'<path {line} d="M0 0A0 10 0 0 1 200 0V100H0Z"/>', FULL, True)
    svg("style-marked-important", '<style>.a{fill:none !important;stroke:red !important}</style>'
        '<rect class="a" width="200" height="100"/><circle class="a" cx="100" cy="50" r="20"/>', PLATE, True)
    svg("sizes-with-units", f'<rect width="20cm" height="100mm" {line}/>', FULL, True, 'width="300mm" height="200mm"')
    svg("link-to-nothing", both + '<use href="#mat"/>', PLATE)
    svg("outline-of-loose-lines", f'<g {line}><line x2="200"/><line x1="200" x2="200" y2="100"/>'
        '<line x1="200" y1="100" y2="100"/><line y1="100"/><circle cx="100" cy="50" r="20"/></g>', PLATE, True)
    svg("pattern-fill", both.replace('fill="none"', 'fill="url(#p)"'), PLATE, True)

    disc = bezier_disc(20)
    part = dict(PLATE, area=20000 - disc)
    steps = "0 0 200 100 re S\n" + pdf_circle(100, 50, 20) + "S\n"
    form = f"<< /Type /XObject /Subtype /Form /BBox [-1 -1 150 101] /Length {len(steps)} >>\nstream\n{steps}\nendstream"
    pdf("form-box-cuts-the-plate", ["/F1 Do"], dict(part, area=15000 - disc, told=True), objects={21: form.encode()})
    pdf("printing-inks", ["0 1 1 0 K " + steps], part, True)
    pdf("black-page", ["0 g 0 0 297.1 209.9 re f"], FULL)
    pdf("hole-in-the-same-fill", ["0 g 0 0 200 100 re 80 30 40 40 re f*"], dict(pieces=1, holes=1, area=18400), True)
    pdf("page-turned-and-cropped", [steps], part, True, "/MediaBox [-50 -50 900 700] /CropBox [-10 -10 800 400] /Rotate 270")


def rarest():
    def twice(d):
        d.blocks.append(("tam", (0, 0), plate(d)))
        d.add(d.insert("tam", 10, 10), d.insert("tam", 10, 10))

    dxf("block-placed-twice", twice, PLATE, True)

    def array(d):
        d.blocks.append(("tam", (0, 0), plate(d)))
        d.add(d.insert("tam", 0, 0, 1, -1, 30, columns=3, rows=2, dx=250, dy=150))

    dxf("array-turned-and-mirrored", array, dict(pieces=6, holes=6, area=6 * PLATE["area"]), True)
    dxf("half-a-hole-lost", lambda d: d.add(d.rectangle(0, 0, 200, 100), d.arc(100, 50, 20, 0, 180)), PLATE)
    dxf("hole-again-as-a-polygon", lambda d: d.add(*plate(d), d.polyline([
        (100 + 20 * math.cos(2 * PI * i / 36), 50 + 20 * math.sin(2 * PI * i / 36)) for i in range(36)])), PLATE)
    dxf("slot-of-lines-and-arcs", lambda d: d.add(
        d.rectangle(0, 0, 200, 100), d.line(60, 40, 140, 40), d.line(140, 60, 60, 60), d.arc(140, 50, 10, 270, 90),
        d.arc(60, 50, 10, 90, 270)), dict(pieces=1, holes=1, area=20000 - 1600 - 100 * PI), True)
    dxf("tapered-width", lambda d: d.add(*plate(d), d.entity("LWPOLYLINE", "0", [("AcDbPolyline", [
        (90, 2), (70, 0), (10, 20), (20, 20), (40, 8), (41, 0), (10, 40), (20, 20)])])), PLATE)
    dxf("parts-far-apart", lambda d: d.add(*plate(d), *plate(d, 3000, 0), *plate(d, 0, 2500)),
        dict(pieces=3, holes=3, area=3 * PLATE["area"]), True)
    dxf("comb-of-fine-slots", lambda d: d.add(d.rectangle(0, 0, 200, 100), *[
        d.rectangle(10 + 4 * i, 20, 1, 60) for i in range(45)]), dict(pieces=1, holes=45, area=20000 - 45 * 60), True)

    line = 'fill="none" stroke="red" stroke-width="0.1"'
    both = f'<g {line}><rect width="200" height="100"/><circle cx="100" cy="50" r="20"/></g>'
    svg("class-on-the-group", '<style>#a *{stroke:red} .cat{fill:none;stroke:#000;stroke-width:.1}</style>'
        '<g id="a" class="cat"><rect width="200" height="100"/><circle cx="100" cy="50" r="20"/></g>', PLATE, True)
    svg("clip-by-reference", f'<defs><rect id="r" width="150" height="100"/><clipPath id="c"><use href="#r"/></clipPath>'
        f'</defs><g clip-path="url(#c)">{both}</g>', dict(PLATE, area=15000 - 400 * PI, told=True))
    svg("polyline-back-to-its-start", f'<polyline points="0,0 200,0 200,100 0,100 0,0" {line}/>'
        f'<circle cx="100" cy="50" r="20" {line}/>', PLATE, True)
    svg("hidden-by-the-group", both + f'<g visibility="hidden"><circle cx="30" cy="30" r="10" {line}/></g>', PLATE, True)

    disc = bezier_disc(20)
    part = dict(PLATE, area=20000 - disc)
    steps = "0 0 200 100 re S\n" + pdf_circle(100, 50, 20) + "S\n"
    pdf("clip-given-back", ["q 0 0 10 10 re W n Q " + steps], part, True)
    pdf("path-painted-at-the-end", ["0 0 200 100 re\n" + pdf_circle(100, 50, 20) + "S"], part, True)
    pdf("hidden-drawing-over", [steps + "q 1 1 1 rg 1 1 1 RG 300 300 m 310 300 l S Q"], part)


if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    dxf_lines(), dxf_places(), dxf_things(), dxf_old(), svgs(), pdfs(), rarer(), rarest()
    (OUT / "truth.json").write_text(json.dumps(TRUTH, ensure_ascii=False, indent=1, sort_keys=True) + "\n", encoding="utf-8")
    print(len(TRUTH), "files")
