"""Plane geometry for the machine file checks. Standard library only."""
import math
from collections import defaultdict

ARC_STEP = 0.002  # chord error when a curve is turned into points


def distance(p, q):
    return math.hypot(p[0] - q[0], p[1] - q[1])


def point_segment(p, a, b):
    dx, dy = b[0] - a[0], b[1] - a[1]
    square = dx * dx + dy * dy
    if square == 0:
        return distance(p, a)
    t = max(0.0, min(1.0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / square))
    return math.hypot(p[0] - a[0] - t * dx, p[1] - a[1] - t * dy)


def area(ring):
    return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(ring, ring[1:] + ring[:1])) / 2


def edges_of(ring, closed=True):
    return list(zip(ring, ring[1:] + ring[:1])) if closed else list(zip(ring, ring[1:]))


def arc_points(center, radius, start, sweep):
    """Points along an arc after its first one; sweep is signed, in radians."""
    step = 2 * math.acos(max(-1.0, 1 - ARC_STEP / max(radius, ARC_STEP)))
    count = max(2, math.ceil(abs(sweep) / step))
    return [(center[0] + radius * math.cos(start + sweep * i / count),
             center[1] + radius * math.sin(start + sweep * i / count)) for i in range(1, count + 1)]


def bulge_points(a, b, bulge):
    """Points from a (left out) to b along a DXF bulge."""
    if bulge == 0:
        return [b]
    sweep = 4 * math.atan(bulge)
    chord = distance(a, b)
    radius = chord / 2 / math.sin(abs(sweep) / 2)
    # The center lies on the chord's normal; left of the chord when the arc is a short left turn.
    height = chord / 2 / math.tan(sweep / 2)
    nx, ny = -(b[1] - a[1]) / chord, (b[0] - a[0]) / chord
    center = ((a[0] + b[0]) / 2 + nx * height, (a[1] + b[1]) / 2 + ny * height)
    points = arc_points(center, radius, math.atan2(a[1] - center[1], a[0] - center[0]), sweep)
    points[-1] = b
    return points


def resample(ring, step, closed=True):
    points = []
    for a, b in edges_of(ring, closed):
        count = max(1, math.ceil(distance(a, b) / step))
        points.extend((a[0] + (b[0] - a[0]) * i / count, a[1] + (b[1] - a[1]) * i / count) for i in range(count))
    if not closed and ring:
        points.append(ring[-1])
    return points


class EdgeGrid:
    """Finds the distance from a point to the nearest of many edges, up to a limit."""

    def __init__(self, edges, cell):
        self.cell = cell
        self.cells = defaultdict(list)
        for edge in edges:
            for key in self._cells(edge):
                self.cells[key].append(edge)

    def _cells(self, edge):
        (ax, ay), (bx, by) = edge
        count = max(1, math.ceil(max(abs(bx - ax), abs(by - ay)) / self.cell * 2))
        keys = set()
        for i in range(count + 1):
            x, y = ax + (bx - ax) * i / count, ay + (by - ay) * i / count
            col, row = math.floor(x / self.cell), math.floor(y / self.cell)
            keys.update((col + i, row + j) for i in (-1, 0, 1) for j in (-1, 0, 1))
        return keys

    def nearest(self, p):
        """Right for anything nearer than half a cell; otherwise infinity or something at least that far."""
        found = self.cells.get((math.floor(p[0] / self.cell), math.floor(p[1] / self.cell)), ())
        return min((point_segment(p, a, b) for a, b in found), default=math.inf)


def inside(point, rings):
    """Even-odd test against a set of rings."""
    x, y = point
    odd = False
    for ring in rings:
        for (ax, ay), (bx, by) in edges_of(ring):
            if (ay > y) != (by > y) and x < ax + (y - ay) * (bx - ax) / (by - ay):
                odd = not odd
    return odd
