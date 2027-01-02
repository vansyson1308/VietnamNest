#!/usr/bin/env python3
"""Reads machine files back and compares them with the shapes they were made from.

usage: check_export.py <manifest.json>

Written from the file formats and the shop's rules, apart from the code that writes the files, so
that a mistake there does not repeat itself here. Needs only the Python standard library.

The manifest lists files with the true shapes in the file's own coordinates:
{"files": [{"path", "kind": "dxf" | "svg" | "gcode", "size": [x, y], "gap": mm or null,
            "parts": [{"rings": [[[x, y], ...], ...], "marks": [{"closed", "points"}]}],
            "maxSegments": optional, "router": {...} for gcode}]}
"""
import json
import math
import os
import sys

import read_dxf
import read_gcode
import read_svg
from geometry import EdgeGrid, area, distance, edges_of, inside, resample

SHAPE_TOLERANCE = 0.03
TOOL_TOLERANCE = 0.02
SAMPLE = 0.5
# Coordinates are kept to 0.0001 mm, so a piece as large as its sheet may stick out by that much.
SLACK = 0.001


def check_drawing(entry, shapes, problems):
    cuts = [item for item in shapes if item["layer"] == "CAT"]
    marks = [item for item in shapes if item["layer"] == "KHAC"]
    rings = [ring for part in entry["parts"] for ring in part["rings"]]
    wanted = [mark for part in entry["parts"] for mark in part["marks"]]
    if len(cuts) != len(rings):
        problems.append(f"has {len(cuts)} cut paths instead of {len(rings)}")
    if len(marks) != len(wanted):
        problems.append(f"has {len(marks)} marks instead of {len(wanted)}")
    if any(not item["closed"] for item in cuts):
        problems.append("has an open cut path")
    compare([(item["points"], True) for item in cuts], [(ring, True) for ring in rings], "cut", problems)
    compare([(item["points"], item["closed"]) for item in marks],
            [(mark["points"], mark["closed"]) for mark in wanted], "mark", problems)
    total = sum(item["segments"] for item in cuts)
    if total > entry.get("maxSegments", math.inf):
        problems.append(f"uses {total} segments, more than {entry['maxSegments']}")
    check_order(cuts, entry, problems)


def compare(read, true, name, problems):
    """Every point of each side lies near the other side."""
    read_edges = [edge for points, closed in read for edge in edges_of(points, closed)]
    true_edges = [edge for points, closed in true for edge in edges_of(points, closed)]
    for side, paths, edges in (("extra", read, true_edges), ("missing", true, read_edges)):
        grid = EdgeGrid(edges, 2.0)
        worst = max(((grid.nearest(p), p) for points, closed in paths for p in resample(points, SAMPLE, closed)),
                    key=lambda found: found[0], default=(0, None))
        if worst[0] > SHAPE_TOLERANCE:
            problems.append(f"has a {name} line {side} by {worst[0]:.3f} mm at {worst[1]}")


def check_order(cuts, entry, problems):
    """Whatever lies inside a closed cut must be cut before it."""
    boxes = [box_of(item["points"]) for item in cuts]
    for i, outer in enumerate(cuts):
        for j in range(i + 1, len(cuts)):
            inner = cuts[j]["points"]
            if holds(boxes[i], boxes[j]) and inside(inner[0], [outer["points"]]):
                problems.append(f"cuts path {i} before path {j}, which lies inside it")


def box_of(points):
    xs, ys = [p[0] for p in points], [p[1] for p in points]
    return min(xs), min(ys), max(xs), max(ys)


def holds(a, b):
    return a[0] <= b[0] and a[1] <= b[1] and a[2] >= b[2] and a[3] >= b[3]


def check_layout(entry, problems):
    """Pieces stay on the sheet, apart from each other."""
    width, height = entry["size"]
    boxes = [box_of([p for ring in part["rings"] for p in ring]) for part in entry["parts"]]
    for i, box in enumerate(boxes):
        if box[0] < -SLACK or box[1] < -SLACK or box[2] > width + SLACK or box[3] > height + SLACK:
            problems.append(f"piece {i} leaves the sheet")
    gap = entry.get("gap")
    if gap is None:
        return
    for i, part in enumerate(entry["parts"]):
        near = [j for j in range(i) if boxes[j][0] < boxes[i][2] + gap and boxes[i][0] < boxes[j][2] + gap
                and boxes[j][1] < boxes[i][3] + gap and boxes[i][1] < boxes[j][3] + gap]
        if not near:
            continue
        grid = EdgeGrid([edge for ring in part["rings"] for edge in edges_of(ring)], 2 * gap + 1)
        for j in near:
            other = entry["parts"][j]["rings"]
            if inside(other[0][0], part["rings"]) or inside(part["rings"][0][0], other):
                problems.append(f"pieces {i} and {j} overlap")
                continue
            least = min(grid.nearest(p) for ring in other for p in resample(ring, 0.5))
            if least < gap - 0.06:
                problems.append(f"pieces {i} and {j} are only {least:.3f} mm apart")


class RouterCheck:
    """The bit must touch every boundary it can reach, at full depth, and never go past it."""

    def __init__(self, entry, cuts, problems):
        self.entry, self.problems = entry, problems
        self.router = router = entry["router"]
        self.radius = router["tool"] / 2
        self.top = router["thickness"] if router["zero"] == "table" else 0.0
        self.bottom = self.top - router["thickness"] - router["through"]
        self.rings = [ring for part in entry["parts"] for ring in part["rings"]]
        self.material = EdgeGrid([edge for ring in self.rings for edge in edges_of(ring)], 4 * self.radius + 1)
        self.boxes = [(box_of([p for ring in part["rings"] for p in ring]), part["rings"]) for part in entry["parts"]]
        self.cuts = cuts

    def run(self):
        cutting = self.take_marks()
        deepest = min((min(a[2], b[2]) for a, b in cutting), default=self.top)
        if abs(deepest - self.bottom) > 2e-3:
            self.problems.append(f"reaches Z{deepest} instead of Z{self.bottom}")
        self.check_distance(cutting)
        bottom_cuts = [cut for cut in cutting if max(cut[0][2], cut[1][2]) < self.bottom + 2e-3]
        self.check_reach(bottom_cuts)
        self.check_loose(bottom_cuts)

    def take_marks(self):
        """Splits off the shallow cuts that follow the marks and checks them."""
        marks = [mark for part in self.entry["parts"] for mark in part["marks"]] if self.router["marks"] else []
        depth = self.top - self.router["markDepth"]
        level = [cut for cut in self.cuts if cut[0][2] == cut[1][2]]
        drawn = [cut for cut in level if abs(cut[0][2] - depth) < 1e-3]
        if not marks:
            return [cut for cut in self.cuts if flat_length(cut) > 0]
        compare([([a[:2], b[:2]], False) for a, b in drawn], [(m["points"], m["closed"]) for m in marks],
                "mark", self.problems)
        kept = set(map(id, drawn))
        return [cut for cut in self.cuts if flat_length(cut) > 0 and id(cut) not in kept]

    def check_distance(self, cutting):
        for a, b in {(a[:2], b[:2]) for a, b in cutting}:
            for p in resample([a, b], 0.4, closed=False):
                off = self.material.nearest(p)
                if abs(off - self.radius) > TOOL_TOLERANCE:
                    self.problems.append(f"runs the bit {off:.3f} mm from a boundary at {p}")
                    return
                if inside(p, self.near_rings(p)):
                    self.problems.append(f"runs the bit inside a piece at {p}")
                    return

    def near_rings(self, p):
        return [ring for box, rings in self.boxes if box[0] <= p[0] <= box[2] and box[1] <= p[1] <= box[3]
                for ring in rings]

    def check_reach(self, bottom_cuts):
        """Every boundary point whose bit position clears all material must have been cut through."""
        path = EdgeGrid([(a[:2], b[:2]) for a, b in bottom_cuts], 2.0)
        missed = 0.0
        for ring in self.rings:
            # Left of the direction of travel is material, for outer rings and holes alike.
            for a, b in edges_of(ring):
                length = distance(a, b)
                if length == 0:
                    continue
                normal = (b[1] - a[1]) / length, -(b[0] - a[0]) / length
                for p in resample([a, b], SAMPLE, closed=False)[:-1]:
                    center = p[0] + normal[0] * self.radius, p[1] + normal[1] * self.radius
                    if self.material.nearest(center) < self.radius - 0.005 or path.nearest(center) < 0.03:
                        continue
                    missed += min(SAMPLE, length)
        allowed = sum(1 for ring in self.rings if area(ring) > 0) * self.router["tabs"] \
            * (self.router["tabWidth"] + 2 * self.router["tool"] + 2)
        if missed > allowed + 2 * SAMPLE:
            self.problems.append(f"leaves about {missed:.1f} mm of boundary uncut")
        if self.router["tabs"] and missed == 0:
            self.problems.append("leaves no tabs")

    def check_loose(self, bottom_cuts):
        """Once a closed path has been cut through, nothing inside it may be cut any more."""
        if self.router["tabs"]:
            return
        finished, loop = [], []
        for a, b in bottom_cuts:
            if loop and distance(loop[-1], a) > 1e-9:
                finished.append((box_of(loop), loop))
                loop = []
            if not loop:
                for box, path in finished:
                    if box[0] < a[0] < box[2] and box[1] < a[1] < box[3] and inside(a[:2], [path]):
                        self.problems.append(f"cuts at {a[:2]} after the piece round it came loose")
                        return
                loop = [a]
            loop.append(b)


def flat_length(cut):
    return distance(cut[0], cut[1])


def check(entry):
    problems = []
    check_layout(entry, problems)
    if entry["kind"] == "gcode":
        cuts = read_gcode.run(entry["path"], entry["router"], problems)
        RouterCheck(entry, cuts, problems).run()
        return problems
    if entry["kind"] == "dxf":
        shapes, found = read_dxf.read(entry["path"])
    else:
        shapes, found, size = read_svg.read(entry["path"])
        if size and max(abs(a - b) for a, b in zip(size, entry["size"])) > 1e-3:
            found.append(f"is {size} instead of {entry['size']}")
    problems.extend(found)
    check_drawing(entry, shapes, problems)
    return problems


def main(arguments):
    if len(arguments) != 1:
        print(__doc__)
        return 2
    with open(arguments[0], encoding="utf-8") as file:
        entries = json.load(file)["files"]
    failed = 0
    for entry in entries:
        try:
            problems = check(entry)
        except (ValueError, KeyError, IndexError, TypeError, ZeroDivisionError) as error:
            problems = [f"cannot be read: {error!r}"]
        failed += bool(problems)
        print(f"{'FAIL' if problems else 'ok  '} {os.path.basename(entry['path'])}")
        for problem in problems[:20]:
            print(f"     {problem}")
    print(f"{len(entries)} files, {failed} with problems")
    return 1 if failed or not entries else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
