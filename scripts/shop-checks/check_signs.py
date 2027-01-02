#!/usr/bin/env python3
"""Measures worked-out sign orders again, from the letters alone.

usage: check_signs.py <folder of *.json.gz written by the SignAudit test>

Every number is found here in another way than the app finds it: offsets by measuring distances back,
coverage by sampling, lengths along the outline, sums by adding up. Needs only the standard library.
"""
import collections
import glob
import gzip
import json
import math
import os
import re
import sys

from geometry import EdgeGrid, area, distance, edges_of, inside, resample

OFFSET_TOLERANCE = 0.02
CODES = {"Face": "M", "Rim": "V", "Back": "D", "Core": "L"}


def box_of(rings):
    points = [p for ring in rings for p in ring]
    return (min(p[0] for p in points), min(p[1] for p in points),
            max(p[0] for p in points), max(p[1] for p in points))


def perimeter(ring):
    return sum(distance(a, b) for a, b in edges_of(ring))


def total_area(rings):
    return sum(area(ring) for ring in rings)


def moved(rings, dx, dy):
    return [[(x + dx, y + dy) for x, y in ring] for ring in rings]


def mirrored(rings):
    return [[(-x, y) for x, y in reversed(ring)] for ring in rings]


def turned(rings, x, y, radians):
    sin, cos = math.sin(radians), math.cos(radians)
    return [[(a * cos - b * sin + x, a * sin + b * cos + y) for a, b in ring] for ring in rings]


def pieces_of(rings):
    """Outer rings with the holes that lie in them, smallest outer first."""
    outers = sorted((ring for ring in rings if area(ring) > 0), key=area)
    pieces = [[ring] for ring in outers]
    for hole in (ring for ring in rings if area(ring) < 0):
        home = next(piece for piece in pieces if inside(middle_edge(hole), [piece[0]]))
        home.append(hole)
    return pieces


def middle_edge(ring):
    return (ring[0][0] + ring[1][0]) / 2, (ring[0][1] + ring[1][1]) / 2


def thin(points, most):
    return points[::max(1, len(points) // most)]


class Shape:
    """Rings with a quick way to measure how far a point is from their edges."""

    def __init__(self, rings, reach):
        self.rings = [[tuple(p) for p in ring] for ring in rings]
        self.box = box_of(self.rings)
        self.grid = EdgeGrid([edge for ring in self.rings for edge in edges_of(ring)], 2 * reach + 2)

    def off(self, point):
        return self.grid.nearest(point)

    def holds(self, point):
        return inside(point, self.rings)

    def samples(self, step):
        x0, y0, x1, y1 = self.box
        for row in range(int((y1 - y0) / step) + 1):
            for col in range(int((x1 - x0) / step) + 1):
                point = x0 + (col + .5) * step, y0 + (row + .5) * step
                if self.holds(point):
                    yield point


def fit(shape, rings, offset):
    """Slides rings until every point lies |offset| from the shape's edge; what is left over, and the move."""
    target = abs(offset)
    points = thin([p for ring in rings for p in ring], 160)
    a, b = shape.box, box_of(rings)
    dx, dy = (a[0] + a[2] - b[0] - b[2]) / 2, (a[1] + a[3] - b[1] - b[3]) / 2
    for _ in range(25):
        sxx = sxy = syy = sx = sy = 0.0
        for x, y in points:
            p = x + dx, y + dy
            off = shape.off(p)
            if not math.isfinite(off):
                continue
            h = 1e-3
            gx = (shape.off((p[0] + h, p[1])) - shape.off((p[0] - h, p[1]))) / (2 * h)
            gy = (shape.off((p[0], p[1] + h)) - shape.off((p[0], p[1] - h))) / (2 * h)
            if target == 0 and off < 2 * h:
                continue
            error = off - target
            sxx, sxy, syy = sxx + gx * gx, sxy + gx * gy, syy + gy * gy
            sx, sy = sx + gx * error, sy + gy * error
        det = sxx * syy - sxy * sxy
        if abs(det) < 1e-9:
            break
        mx, my = (syy * sx - sxy * sy) / det, (sxx * sy - sxy * sx) / det
        dx, dy = dx - mx, dy - my
        if abs(mx) + abs(my) < 1e-5:
            break
    worst = max(abs(shape.off((x + dx, y + dy)) - target) for x, y in points)
    return worst, dx, dy


class SignCheck:
    def __init__(self, sign, faults, facts):
        self.sign, self.faults, self.facts = sign, faults, facts
        self.glyphs = [[[tuple(p) for p in ring] for ring in glyph["rings"]] for glyph in sign["glyphs"]]
        self.pieces = [(i, piece) for i, rings in enumerate(self.glyphs) for piece in pieces_of(rings)]
        self.parts = [dict(part, rings=[[tuple(p) for p in ring] for ring in part["rings"]]) for part in sign["parts"]]
        self.flagged = {glyph for notice in sign["notices"] for glyph in notice["Glyphs"]}

    def fault(self, kind, text):
        self.faults.append((kind, text))

    def run(self):
        if self.sign["isPanel"]:
            self.check_cut_out()
        else:
            self.check_layers()
            self.check_returns()
            if self.sign["panel"]:
                self.check_background()
        self.check_depth()
        if self.sign["leds"]:
            self.check_leds()
            self.check_power()
        elif self.sign["lighting"] != "None":
            self.fault("den", "a lit sign without LEDs")
        self.check_money()
        self.check_words()
        self.check_advice()

    # Layers: every piece of every letter, in every layer, at its offset, the right way round.
    def check_layers(self):
        left = {part["Id"]: part["Quantity"] for part in self.parts if self.role_of(part)}
        for layer in self.sign["layers"]:
            role, offset = layer["role"], layer["offset"]
            for glyph, piece in self.pieces:
                shape = Shape(piece if not layer["mirrored"] else mirrored(piece), abs(offset) + 12)
                found = self.find(shape, layer, left) or self.find_turned(shape, layer, left)
                if not found and self.find_jointed(shape, layer, left):
                    continue
                if not found:
                    hopeless = offset < 0 and glyph in self.flagged
                    if not hopeless:
                        self.fault("mat", f"no {role} for {self.name(glyph)}")
                    continue
                part, dx, dy = found
                if part["MaterialId"] != layer["material"]:
                    self.fault("vat-lieu", f"{part['Id']} is {part['MaterialId']}, not {layer['material']}")
                self.check_whole(shape, part, dx, dy, layer)
                if role == "Back" and self.sign["leds"]:
                    self.check_crosses(part, glyph, piece, dx, dy, layer)
        for code, count in left.items():
            if count:
                self.fault("thua", f"{code} is cut {count} times more than needed")

    def role_of(self, part):
        code = re.sub(r"^[A-Z]*(\d+-\d+-)", "", part["Id"])
        return next((role for role, letter in CODES.items() if code[:1] == letter), None)

    def name(self, glyph):
        return f"{self.sign['glyphs'][glyph]['Text']} (#{glyph + 1})"

    def find(self, shape, layer, left):
        """The part this piece becomes; broken ones are put together from their numbered bits."""
        role, offset = layer["role"], layer["offset"]
        groups = collections.defaultdict(list)
        for part in self.parts:
            if self.role_of(part) == role and left[part["Id"]] > 0:
                groups[re.sub(r"(-[MVDL])\d+$", r"\1", part["Id"])].append(part)
        for bits in groups.values():
            if role == "Rim":
                outer = max(bits, key=lambda part: part["rings"] and box_of(part["rings"])[2])
                if not self.same_size(shape, outer, 0):
                    continue
                worst, dx, dy = fit(shape, [max(outer["rings"], key=area)], 0)
            else:
                outer = max(bits, key=lambda part: total_area(part["rings"]))
                if not self.same_size(shape, outer, offset) and len(bits) == 1:
                    continue
                worst, dx, dy = fit(shape, outer["rings"], offset)
            if worst > OFFSET_TOLERANCE:
                continue
            for bit in bits:
                left[bit["Id"]] -= 1
            return dict(outer, bits=bits), dx, dy
        return None

    def find_turned(self, shape, layer, left):
        """Brushed sheet may run up the letters: then every part of it lies on its side."""
        if not layer["material"].startswith("inox-304"):
            return None
        kept = self.parts
        self.parts = [dict(part, rings=turned(part["rings"], 0, 0, -math.pi / 2), marks=[
            dict(mark, points=turned([mark["points"]], 0, 0, -math.pi / 2)[0]) for mark in part["marks"]])
            for part in kept if part["MaterialId"] == layer["material"]]
        try:
            return self.find(shape, layer, left)
        finally:
            self.parts = kept

    def find_jointed(self, shape, layer, left):
        """A piece no sheet holds is cut in parts: laid against the letter they must cover it once, no more."""
        offset, rim = layer["offset"], layer["role"] == "Rim"
        for quarter in ((0, 1) if layer["material"].startswith("inox-304") else (0,)):
            groups = collections.defaultdict(list)
            for part in self.parts:
                whole = re.sub(r"\d+$", "", part["Id"])
                if self.role_of(part) == layer["role"] and left[part["Id"]] > 0 and whole != part["Id"]:
                    groups[whole].append(part)
            for bits in groups.values():
                laid = [self.lay(shape, turned(bit["rings"], 0, 0, -quarter * math.pi / 2), offset) for bit in bits]
                if not all(laid):
                    continue
                for p in shape.samples(max(5.0, min(shape.box[2] - shape.box[0], shape.box[3] - shape.box[1]) / 40)):
                    off, count = shape.off(p), sum(inside(p, rings) for rings in laid)
                    wanted = 1 if not rim or off < layer["rim"] else 0
                    if count != wanted and off > abs(offset) + .1 and not (rim and abs(off - layer["rim"]) < .1):
                        self.fault("moi-noi", f"{bits[0]['Id']}: {count} parts at a spot {off:.1f} mm in")
                        break
                for bit in bits:
                    left[bit["Id"]] -= 1
                    if bit["MaterialId"] != layer["material"]:
                        self.fault("vat-lieu", f"{bit['Id']} is {bit['MaterialId']}, not {layer['material']}")
                return True
        return False

    @staticmethod
    def lay(shape, rings, offset):
        """Slides a part into a corner of the letter's box, so that most of its edge follows the letter's."""
        a, b = shape.box, box_of(rings)
        points = thin([p for ring in rings for p in resample(ring, 10)], 300)

        def follows(dx, dy, play):
            return sum(abs(shape.off((x + dx, y + dy)) - abs(offset)) < play for x, y in points)

        for left in (a[0] - offset - b[0], a[2] + offset - b[2]):
            for dy in (a[1] - offset - b[1], a[3] + offset - b[3]):
                # An inset slanted corner lies further in than the inset.
                dx = left
                for step in (.5, .05) if offset else ():
                    dx = max((dx + i * step for i in range(-40, 41)), key=lambda x: follows(x, dy, 1.1 * step))
                there = moved(rings, dx, dy)
                if follows(dx, dy, .1) > .4 * len(points) and all(
                        shape.holds(p) or shape.off(p) < .1 for ring in there for p in resample(ring, 10)):
                    return there
        return None

    def same_size(self, shape, part, offset):
        a, b = shape.box, box_of(part["rings"])
        play = 8 * max(0.0, -offset) + 0.05
        return all(abs((a[i + 2] - a[i]) + 2 * offset - (b[i + 2] - b[i])) <= play for i in (0, 1))

    def check_whole(self, shape, part, dx, dy, layer):
        """Everything deeper in than the offset is there and nothing else. A rim is open where acrylic shows."""
        if len(part["bits"]) > 1:
            return
        rings = moved(part["rings"], dx, dy)
        edges = shape.rings if layer["role"] != "Rim" else []
        if edges and len(edges) != len(rings):
            self.fault("mat", f"{part['Id']} has {len(rings)} edges, the letter {len(edges)}")
        worst = max(abs(shape.off(p) - abs(layer["offset"])) for ring in rings for p in ring) if edges else 0
        if worst > OFFSET_TOLERANCE:
            self.fault("mat", f"{part['Id']} has a corner {worst:.2f} mm off")
        x0, y0, x1, y1 = shape.box
        step = max(3.0, min(x1 - x0, y1 - y0) / 18)
        depth = max(0.0, -layer["offset"])
        for p in shape.samples(step):
            off = shape.off(p)
            there = inside(p, rings)
            if layer["role"] == "Rim":
                if off < layer["rim"] - .05 and not there or off > layer["rim"] + .05 and there:
                    self.fault("vien", f"{part['Id']} is wrong {off:.2f} mm in")
                    return
            elif off > depth + .05 and not there:
                self.fault("mat", f"{part['Id']} misses a spot {off:.1f} mm in")
                return

    def check_crosses(self, part, glyph, piece, dx, dy, layer):
        """The crosses on the back stand where the modules are."""
        flip = -1 if layer["mirrored"] else 1
        wanted = sorted((flip * p[0] - dx, p[1] - dy) for p in self.sign["leds"]["positions"]
                        if p[3] == glyph and inside((p[0], p[1]), piece))
        # Equal letters share one drawing, so compare as sets of spots on the part.
        lines = [m["points"] for bit in part["bits"] for m in bit["marks"] if not m["Closed"] and len(m["points"]) == 2]
        longs = [((a[0] + b[0]) / 2, (a[1] + b[1]) / 2) for a, b in lines if abs(distance(a, b) - 12) < .01]
        if len(part["bits"]) == 1:
            for spot in wanted:
                if min((distance(spot, at) for at in longs), default=9) > .05:
                    self.fault("dau-led", f"{part['Id']} has no cross at a module of {self.name(glyph)}")
                    return

    # Sides: as long as the outline they follow.
    def check_returns(self):
        sides = self.sign["sides"]
        if sides is None:
            if self.sign["returns"]:
                self.fault("thanh", "sides on a flat letter")
            return
        have = collections.Counter()
        for strip in self.sign["returns"]:
            have[strip["Glyph"]] += strip["LengthMm"]
        splits = collections.Counter(strip["Glyph"] for strip in self.sign["returns"])
        coil = sides["sheet"] is None
        for glyph, rings in enumerate(self.glyphs):
            true = sum(middle_length(ring, sides["ThicknessMm"]) for ring in rings)
            joins = splits[glyph] if coil else splits[glyph] - len(rings)
            extra = have[glyph] - true - 15 * joins  # ends and lengths lap 15 mm
            if abs(extra) > 1 + .006 * true:
                self.fault("thanh", f"sides of {self.name(glyph)} are {extra:+.1f} mm off over {true:.0f} mm")
            self.facts["thanh"].append(extra / true)
        if coil:
            return
        cut = sum(box_of(p["rings"])[2] * p["Quantity"] for p in self.parts if re.search(r"-T\d+$", p["Id"]))
        if abs(cut - sum(have.values())) > .5:
            self.fault("thanh", f"{cut:.0f} mm of strip is cut for {sum(have.values()):.0f} mm of sides")

    def check_background(self):
        width, height = self.sign["panel"]
        panels = [part for part in self.parts if part["Name"].startswith("Tấm nền")]
        if abs(sum(total_area(p["rings"]) * p["Quantity"] for p in panels) - width * height) > 1:
            self.fault("nen", "the background panel has another area than asked")

    # A panel with the letters cut out of it.
    def check_cut_out(self):
        panels = [part for part in self.parts if part["Name"].startswith("Tấm nền")]
        loose = [part for part in self.parts if part["Name"].startswith("Lòng")]
        acrylic = [part for part in self.parts if part["Name"].startswith("Mica độn")]
        letters = sum(total_area(rings) for rings in self.glyphs)
        whole = self.sign["frame"][0] * self.sign["frame"][1]
        cut = sum(total_area(part["rings"]) * part["Quantity"] for part in panels + loose)
        if abs(whole - letters - cut) > max(5, 1e-4 * whole):
            self.fault("khoet", f"panel {whole:.0f} - letters {letters:.0f} is not {cut:.0f} mm²")
        holes = sum(1 for rings in self.glyphs for ring in rings if area(ring) < 0)
        if sum(part["Quantity"] for part in loose) < holes:
            self.fault("khoet", f"{sum(p['Quantity'] for p in loose)} loose counters for {holes} holes")
        marks = [mark for part in acrylic for mark in part["marks"] if mark["Closed"]]
        if len(marks) < sum(part["Quantity"] for part in loose):
            self.fault("khoet", f"{len(marks)} places engraved for {sum(p['Quantity'] for p in loose)} loose counters")
        if acrylic and sum(total_area(p["rings"]) for p in acrylic) < letters:
            self.fault("khoet", "the acrylic is smaller than the letters")

    # Depth of the sides: research 1, 3.2.
    def check_depth(self):
        tallest = max(glyph["HeightMm"] for glyph in self.sign["glyphs"])
        depth, sides = self.sign["depth"], self.sign["sides"]
        if self.sign["isPanel"] or sides is None:
            return
        usual = [(0, 20, 40), (225, 30, 50), (375, 40, 60), (600, 50, 80), (800, 60, 100), (1200, 90, 150),
                 (1900, 100, 200)]
        low, high = next((a, b) for height, a, b in reversed(usual) if tallest >= height)
        if sides["heights"]:
            high, low = max(high, min(sides["heights"])), min(low, max(sides["heights"]))
            if depth not in sides["heights"]:
                self.fault("cao-thanh", f"{depth} mm is not sold")
        if not low <= depth <= high:
            self.fault("cao-thanh", f"sides {depth} mm for letters {tallest} mm")

    def check_leds(self):
        leds = self.sign["leds"]
        pitch, half, wide = leds["PitchMm"], leds["LengthMm"] / 2, leds["WidthMm"] / 2
        wall = (self.sign["sides"] or {"ThicknessMm": 0})["ThicknessMm"]
        spots = leds["positions"]
        boxes = [module_box(p, half, wide) for p in spots]
        for i, a in enumerate(spots):
            for j in range(i):
                b = spots[j]
                gap = math.hypot(a[0] - b[0], a[1] - b[1])
                if gap < .55 * pitch - .01:
                    self.fault("led-gan", f"modules {gap:.0f} mm apart at pitch {pitch:.0f}")
                if gap < 2 * half + 2 and boxes_touch(boxes[i], boxes[j]):
                    self.fault("led-de", f"two modules lie over each other at {a[0]:.0f}, {a[1]:.0f}")
        dark = []
        for glyph, piece in self.pieces:
            shape = Shape(piece, pitch)
            own = [(p, box) for p, box in zip(spots, boxes) if p[3] == glyph and shape.holds((p[0], p[1]))]
            if not self.sign["isPanel"]:
                for p, box in own:
                    least = min(shape.off(q) for q in resample(box, 4))
                    if least < wall + .5 or not all(shape.holds(q) for q in box):
                        self.fault("led-thanh", f"a module of {self.name(glyph)} is {least:.1f} mm from the edge, "
                                                f"wall {wall}")
            if self.sign["isPanel"]:
                own = [(p, None) for p in spots]
            share, worst = self.darkness(shape, [p for p, _ in own], pitch)
            dark.append(share)
            if worst > 1.25 * pitch and share > .04 and glyph not in self.flagged:
                self.fault("toi", f"{self.name(glyph)}: {share:.0%} of the face is dark, worst {worst:.0f} mm "
                                  f"at pitch {pitch:.0f}")
            if self.sign["isPanel"] and worst > .8 * pitch + .1 and glyph not in self.flagged:
                self.fault("toi", f"{self.name(glyph)} is {worst:.0f} mm from a module behind the panel")
        self.facts["toi"].append(max(dark, default=0))
        if len(spots) and not self.sign["isPanel"]:
            self.facts["led/m2"].append(len(spots) / (sum(total_area(r) for r in self.glyphs) / 1e6))
        stray = [p for p in spots if not self.sign["isPanel"] and not inside((p[0], p[1]), self.glyphs[int(p[3])])]
        if stray:
            self.fault("led-ngoai", f"{len(stray)} modules lie outside their letters")
        runs = collections.Counter(p[4] for p in spots)
        if runs and max(runs.values()) > leds["MaxPerRun"]:
            self.fault("nhanh", f"{max(runs.values())} modules on one run")
        if sorted(runs) != list(range(1, leds["RunCount"] + 1)):
            self.fault("nhanh", "runs are not numbered 1, 2, 3...")

    @staticmethod
    def darkness(shape, spots, pitch):
        """Share of the face, 8 mm or more from its edge, that is over 0.8 pitch plus half a stroke away."""
        x0, y0, x1, y1 = shape.box
        step = max(4.0, math.sqrt((x1 - x0) * (y1 - y0) / 1500))
        seen = far = 0
        worst = 0.0
        for p in shape.samples(step):
            off = shape.off(p)
            if off < 8:
                continue
            seen += 1
            nearest = min((math.hypot(p[0] - s[0], p[1] - s[1]) for s in spots), default=math.inf)
            worst = max(worst, nearest)
            far += nearest > pitch
        return (far / seen if seen else 0), worst

    def check_power(self):
        leds = self.sign["leds"]
        stock = {item["Id"]: item for item in leds["stock"]}
        load = len(leds["positions"]) * leds["moduleWatts"]
        if abs(load - leds["Watts"]) > .01:
            self.fault("nguon", f"load is {leds['Watts']} W, not {load}")
        usable = sum(stock[item["id"]]["UsableWatts"] * item["count"] for item in leds["supplies"])
        if usable < 1.25 * load - .01:
            self.fault("nguon", f"{usable:.0f} W of supplies for {1.25 * load:.0f} W")
        paid = sum(stock[item["id"]]["PriceVnd"] * item["count"] for item in leds["supplies"])
        best = cheapest(1.25 * load, list(stock.values()))
        if load and paid > best:
            self.fault("nguon", f"supplies cost {paid}, {best} would do")

    def check_money(self):
        lines = self.sign["cost"]
        for line in lines:
            if abs(line["AmountVnd"] - line["Quantity"] * line["UnitCostVnd"]) > .51:
                self.fault("tien", f"{line['Name']}: {line['Quantity']} x {line['UnitCostVnd']} is not "
                                   f"{line['AmountVnd']}")
        direct = sum(line["AmountVnd"] for line in lines)
        # Rent, power and wear go by the hours worked, not by what the sheets cost.
        work = sum(line["AmountVnd"] for line in lines if line["group"] == "Work")
        if abs(direct + work * self.sign["overhead"] / 100 - self.sign["costTotal"]) > 1:
            self.fault("tien", "costs do not add up")
        copies = self.sign["copies"]
        if self.sign["leds"]:
            bought = sum(line["Quantity"] for line in lines if line["group"] == "Led")
            if bought != copies * len(self.sign["leds"]["positions"]):
                self.fault("tien", f"{bought} modules paid for")
        coil = [line for line in lines if line["group"] == "Return" and line["Unit"] == "m"]
        meters = copies * sum(strip["LengthMm"] for strip in self.sign["returns"]) / 1000
        if coil and abs(sum(line["Quantity"] for line in coil) - meters) > .001:
            self.fault("tien", "sides paid for are not the sides needed")
        ratio = self.sign["costTotal"] / max(1, self.sign["draftTotal"])
        self.facts["von sau/truoc xep"].append(ratio)

    def check_words(self):
        for notice in self.sign["notices"] + self.sign["shown"]:
            text = notice["Text"]
            if not text.endswith(".") or re.search(r"[a-z]-[a-z0-9]", text) or "  " in text or len(text) > 300:
                self.fault("cau-chu", text)

    def check_advice(self):
        """One step to the height that was advised ends every complaint about height."""
        steps = self.sign["advice"]
        if not steps:
            return
        left = [notice["Text"] for notice in steps[0]["left"] if "cao từ" in notice["Text"]]
        if left:
            chain = " > ".join(str(step["heights"]) for step in steps)
            self.fault("loi-khuyen", f"after {chain}: {left[0]}")


def middle_length(ring, thickness):
    """Length of the line half a wall inside a boundary: walls stand in the letter, holes turn the other way."""
    points = [p for p, q in zip(ring, ring[1:] + ring[:1]) if distance(p, q) > 1e-6]
    length = perimeter(points)
    for i, at in enumerate(points):
        before, after = points[i - 1], points[(i + 1) % len(points)]
        ux, uy, vx, vy = at[0] - before[0], at[1] - before[1], after[0] - at[0], after[1] - at[1]
        turn = math.atan2(ux * vy - uy * vx, ux * vx + uy * vy)
        length -= thickness * max(-4, min(4, math.tan(turn / 2)))
    return length


def module_box(spot, half, wide):
    x, y, sin, cos = spot[0], spot[1], math.sin(spot[2]), math.cos(spot[2])
    return [(x + a * cos - b * sin, y + a * sin + b * cos)
            for a, b in ((-half, -wide), (half, -wide), (half, wide), (-half, wide))]


def boxes_touch(a, b):
    """Two rectangles overlap unless an edge of one has the other wholly outside."""
    for one, other in ((a, b), (b, a)):
        for p, q in edges_of(one):
            if all((q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0]) <= 1e-9 for r in other):
                return False
    return True


def cheapest(watts, stock):
    if watts <= 0:
        return 0
    best = math.inf
    usable = sorted(stock, key=lambda item: -item["UsableWatts"])

    def search(index, need, paid):
        nonlocal best
        if need <= 1e-9:
            best = min(best, paid)
            return
        if index == len(usable) or paid >= best:
            return
        item = usable[index]
        for count in range(math.ceil(need / item["UsableWatts"] - 1e-9), -1, -1):
            search(index + 1, need - count * item["UsableWatts"], paid + count * item["PriceVnd"])

    search(0, watts, 0)
    return best


class OrderCheck:
    def __init__(self, order, faults, facts):
        self.order, self.faults, self.facts = order, faults, facts

    def fault(self, kind, text):
        self.faults.append((kind, text))

    def run(self):
        for sign in self.order["signs"]:
            SignCheck(sign, self.faults, self.facts).run()
        self.parts = {part["Id"]: part for sign in self.order["signs"] for part in sign["parts"]}
        self.check_sheets()
        self.check_colors()
        self.check_sheet_money()
        self.check_quote()
        self.check_papers()
        for fault in self.order["files"]:
            self.fault("file-may", fault[:600])
        self.facts["tinh ms"].append(self.order["draftingMs"])
        self.facts["xep s"].append(self.order["nestingMs"] / 1000)

    def check_sheets(self):
        placed = collections.Counter()
        for plan in self.order["plans"]:
            metal = plan["family"] in ("Stainless", "StainlessMirror", "Galvanized", "Steel", "Aluminium")
            routed = plan["family"] in ("Formex", "AluComposite", "Wood")
            gap = 5 if routed else max(2, plan["ThicknessMm"])
            margin = 15 if routed else 10
            for left in plan["unplaced"]:
                self.fault("thieu", f"{left['Id']} x{left['Quantity']} is on no sheet: {left['Reason']}")
            for sheet in plan["sheets"]:
                laid = []
                for part in sheet["parts"]:
                    placed[part["id"]] += 1
                    source = self.parts[part["id"]]
                    if source["MaterialId"] != plan["material"]:
                        self.fault("vat-lieu", f"{part['id']} lies on {plan['material']}")
                    if not plan["turns"] and abs(math.sin(part["at"][2])) > 1e-6:
                        self.fault("xoay", f"{part['id']} is turned on {plan['material']}")
                    laid.append(turned(source["rings"], *part["at"]))
                self.check_sheet(sheet, laid, gap, margin, metal)
        for sign in self.order["signs"]:
            for part in sign["parts"]:
                wanted = part["Quantity"] * sign["copies"]
                if placed[part["Id"]] != wanted:
                    self.fault("thieu", f"{part['Id']} is cut {placed[part['Id']]} times, not {wanted}")

    def check_sheet(self, sheet, laid, gap, margin, metal):
        length, width = sheet["LengthMm"], sheet["WidthMm"]
        boxes = [box_of(rings) for rings in laid]
        for box in boxes:
            edge = min(box[0], box[1], length - box[2], width - box[3])
            if edge < -.002:
                self.fault("tam", f"a piece leaves the sheet by {-edge:.3f} mm")
            elif edge < margin - .06 and len(laid) > 1:
                self.fault("mep", f"a piece lies {edge:.2f} mm from the edge, margin {margin}")
        grids = [None] * len(laid)
        for i, a in enumerate(boxes):
            for j in range(i):
                b = boxes[j]
                if a[0] > b[2] + gap or b[0] > a[2] + gap or a[1] > b[3] + gap or b[1] > a[3] + gap:
                    continue
                for k in (i, j):
                    if grids[k] is None:
                        grids[k] = Shape(laid[k], gap)
                least = min(min((grids[j].off(p) for ring in laid[i] for p in ring), default=math.inf),
                            min((grids[i].off(p) for ring in laid[j] for p in ring), default=math.inf))
                x0, y0, x1, y1 = max(a[0], b[0]), max(a[1], b[1]), min(a[2], b[2]), min(a[3], b[3])
                if any(grid.holds(p) for grid, other in ((grids[i], laid[j]), (grids[j], laid[i]))
                       for ring in other for p in resample(ring, 6) if x0 < p[0] < x1 and y0 < p[1] < y1):
                    self.fault("chong", "two pieces lie over each other")
                elif least < gap - .05:
                    self.fault("khe", f"two pieces {least:.2f} mm apart, gap {gap}")

    def check_colors(self):
        """A sheet holds one color: the color of the signs whose fronts are on it."""
        color = {}
        for number, sign in enumerate(self.order["signs"]):
            fronts = [layer["material"] for layer in sign["layers"] if layer["role"] in ("Face", "Panel")]
            for part in sign["parts"]:
                if part["MaterialId"] in fronts and part["MaterialId"].startswith("mica-mau"):
                    color[part["Id"]] = sign["color"]
        for plan in self.order["plans"]:
            if any(color.get(part["id"], "") != plan.get("color", "") for s in plan["sheets"] for part in s["parts"]):
                self.fault("mau", f"a sheet of {plan['material']} is bought in {plan.get('color')!r}")
            for sheet in plan["sheets"]:
                found = {color.get(part["id"]) for part in sheet["parts"]}
                if len(found) > 1:
                    self.fault("mau", f"{found} share a sheet of {plan['material']}")

    def check_sheet_money(self):
        opened = sum(sheet["PriceVnd"] for plan in self.order["plans"] for sheet in plan["sheets"])
        lines = [line for sign in self.order["signs"] for line in sign["cost"]]
        paid = sum(line["AmountVnd"] for line in lines if line["group"] == "Sheet")
        if opened and abs(opened - paid) > 1:
            self.fault("tien", f"sheets cost {opened}, the signs carry {paid}")
        kept = sum(piece["value"] for piece in self.order["offcuts"])
        back = -sum(line["AmountVnd"] for line in lines if line["group"] == "Offcut")
        if abs(kept - back) > 1:
            self.fault("tien", f"leftovers are worth {kept}, {back} is taken off")
        if kept > opened:
            self.fault("tien", "leftovers are worth more than the sheets")

    def check_quote(self):
        quote = self.order["quote"]
        for line in quote["lines"]:
            if line["AmountVnd"] != round(line["Quantity"] * line["UnitPriceVnd"]):
                self.fault("bao-gia", f"{line['Description']} is multiplied wrongly")
        total = sum(line["AmountVnd"] for line in quote["lines"])
        if total != quote["SubtotalVnd"]:
            self.fault("bao-gia", "the lines do not add up")
        after = total - round(total * quote["DiscountPercent"] / 100)
        tax = math.floor(after * (quote["VatPercent"] or 0) / 100 + .5)
        if quote["TotalVnd"] != after + tax:
            self.fault("bao-gia", f"the total is {quote['TotalVnd']}, not {after + tax}")
        if len(quote["lines"]) < len(self.order["signs"]) + 1:
            self.fault("bao-gia", "a sign is missing from the quote")

    def check_papers(self):
        papers, quote = self.order["papers"], self.order["quote"]
        for amount in [quote["TotalVnd"], *(line["AmountVnd"] for line in quote["lines"])]:
            if f"{amount:,}".replace(",", ".") not in papers["quote"]:
                self.fault("giay", f"{amount} is not on the quote")
        for word in ("giá vốn", "Giá vốn", "Lãi"):
            if word in papers["quote"]:
                self.fault("giay", f"the customer's quote says {word}")
        for sign in self.order["signs"]:
            count = len(sign["leds"]["positions"]) if sign["leds"] else 0
            if count and f"{count} cái" not in papers["ticket"]:
                self.fault("giay", "the ticket has another number of LEDs")
        for plan in self.order["plans"]:
            if f"tấm 1/{len(plan['sheets'])}" not in papers["sheets"]:
                self.fault("giay", f"no cutting sheet 1/{len(plan['sheets'])} for {plan['material']}")
        if "đ" in re.findall(r"\d{1,3}(?:\.\d{3})+ (đ)", papers["ticket"]):
            self.fault("giay", "the workshop's ticket shows money")


def main(arguments):
    if len(arguments) != 1:
        print(__doc__)
        return 2
    kinds, bad = collections.Counter(), 0
    facts = collections.defaultdict(list)
    files = sorted(glob.glob(os.path.join(arguments[0], "*.json.gz")))
    for path in files:
        with gzip.open(path, "rt", encoding="utf-8") as file:
            order = json.load(file)
        faults = []
        if "crash" in order:
            faults.append(("sap", order["crash"][:1500]))
        else:
            OrderCheck(order, faults, facts).run()
        bad += bool(faults)
        print(f"{'FAIL' if faults else 'ok  '} {order['name']}")
        seen = collections.Counter(faults)
        kinds.update({kind for kind, _ in faults})
        for (kind, text), count in list(seen.items())[:14]:
            print(f"     [{kind}] {text}" + (f"  x{count}" if count > 1 else ""))
    print(f"\n{len(files)} orders, {bad} with faults: {dict(kinds.most_common())}")
    for name, values in facts.items():
        values.sort()
        print(f"  {name}: {values[0]:.4g} .. {values[len(values) // 2]:.4g} .. {values[-1]:.4g}")
    return 1 if bad or not files else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
