"""Reads the SVG subset a laser file may hold: path with M L A Z, and circle."""
import math
import re
import xml.etree.ElementTree as ElementTree

from geometry import arc_points

SPACE = "{http://www.w3.org/2000/svg}"
LAYERS = {"#FF0000": "CAT", "#0000FF": "KHAC", "#00E000": "PHU"}
TOKENS = re.compile(r"[MLAZ]|-?\d+(?:\.\d+)?")


def read(path):
    problems = []
    root = ElementTree.parse(path).getroot()
    if root.tag != SPACE + "svg":
        return [], ["is not an SVG"], None
    size = [root.get(name, "") for name in ("width", "height")]
    if not all(re.fullmatch(r"\d+(\.\d+)?mm", value) for value in size):
        problems.append(f"does not give its size in mm: {size}")
    width, height = (float(value.replace("mm", "")) for value in size)
    if [float(value) for value in root.get("viewBox", "").split()] != [0, 0, width, height]:
        problems.append("has a viewBox that is not its size in mm")
    shapes = []
    for item in root:
        layer = LAYERS.get(item.get("stroke"))
        if layer is None or item.get("fill") != "none":
            problems.append(f"has a shape with stroke {item.get('stroke')} and fill {item.get('fill')}")
        if item.tag == SPACE + "circle":
            center = float(item.get("cx")), float(item.get("cy"))
            points, closed = arc_points(center, float(item.get("r")), 0.0, 2 * math.pi), True
        elif item.tag == SPACE + "path":
            points, closed = read_path(item.get("d"), problems)
        else:
            problems.append(f"holds a {item.tag}")
            continue
        shapes.append({"kind": item.tag[len(SPACE):], "layer": layer, "closed": closed,
                       "points": [(x, height - y) for x, y in points], "segments": 1})
    return shapes, problems, (width, height)


def read_path(data, problems):
    tokens = TOKENS.findall(data)
    if "".join(tokens) != re.sub(r"\s+", "", data):
        problems.append(f"has a path it cannot read: {data[:60]}")
    points, closed, at = [], False, 0
    while at < len(tokens):
        command = tokens[at]
        count = {"M": 2, "L": 2, "A": 7, "Z": 0}[command]
        values = [float(value) for value in tokens[at + 1:at + 1 + count]]
        at += 1 + count
        if command == "Z":
            closed = True
        elif command == "A":
            points.extend(svg_arc(points[-1], values))
        else:
            points.append(tuple(values))
    if closed and math.dist(points[0], points[-1]) < 1e-4:
        points.pop()
    return points, closed


def svg_arc(start, values):
    """The endpoint form of the SVG specification, appendix F.6.5, for a circle."""
    radius, _, _, large, sweep, x, y = values
    dx, dy = (start[0] - x) / 2, (start[1] - y) / 2
    half = dx * dx + dy * dy
    radius = max(radius, math.sqrt(half))
    factor = math.sqrt(max(0.0, (radius * radius - half) / half))
    if large == sweep:
        factor = -factor
    center = (factor * dy + (start[0] + x) / 2, -factor * dx + (start[1] + y) / 2)
    begin = math.atan2(start[1] - center[1], start[0] - center[0])
    turn = math.atan2(y - center[1], x - center[0]) - begin
    turn %= 2 * math.pi
    if not sweep:
        turn -= 2 * math.pi
    return arc_points(center, radius, begin, turn)
