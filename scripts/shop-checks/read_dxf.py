"""Reads a DXF by its group codes and checks the structure a strict reader needs."""
import math

from geometry import arc_points, bulge_points, distance

LAYERS = {"CAT": 1, "KHAC": 5, "PHU": 3}
ENTITIES = {
    "AC1015": {"LWPOLYLINE", "LINE", "CIRCLE"},
    "AC1009": {"POLYLINE", "VERTEX", "SEQEND", "LINE", "CIRCLE", "ARC"},
}
SECTIONS = {
    "AC1015": ["HEADER", "CLASSES", "TABLES", "BLOCKS", "ENTITIES", "OBJECTS"],
    "AC1009": ["HEADER", "TABLES", "BLOCKS", "ENTITIES"],
}
TABLES_2000 = {"VPORT", "LTYPE", "LAYER", "STYLE", "VIEW", "UCS", "APPID", "DIMSTYLE", "BLOCK_RECORD"}


def read_pairs(path, problems):
    raw = open(path, "rb").read()
    if any(byte > 126 for byte in raw):
        problems.append("holds characters that are not plain ASCII")
    lines = raw.decode("latin-1").replace("\r\n", "\n").split("\n")
    if lines[-1] == "":
        lines.pop()
    if len(lines) % 2:
        problems.append("has an odd number of lines")
    pairs = []
    for i in range(0, len(lines) - 1, 2):
        try:
            pairs.append((int(lines[i]), lines[i + 1].strip()))
        except ValueError:
            problems.append(f"line {i + 1} is not a group code: {lines[i]!r}")
            return pairs
    return pairs


def split_records(pairs):
    records = []
    for code, value in pairs:
        if code == 0:
            records.append((value, []))
        elif records:
            records[-1][1].append((code, value))
    return records


def first(groups, code, default=None):
    return next((value for key, value in groups if key == code), default)


def number(groups, code):
    return float(first(groups, code, "nan"))


def read(path):
    """Returns (shapes, problems); a shape is a dict with layer, closed, points, kind."""
    problems = []
    pairs = read_pairs(path, problems)
    records = split_records(pairs)
    if not records or records[-1][0] != "EOF":
        problems.append("does not end with EOF")
    sections = {}
    current = None
    order = []
    for kind, groups in records:
        if kind == "SECTION":
            current = first(groups, 2)
            order.append(current)
            sections[current] = [(kind, groups)]
        elif kind == "ENDSEC":
            current = None
        elif current:
            sections[current].append((kind, groups))
        elif kind != "EOF":
            problems.append(f"{kind} lies outside every section")
    header = read_header(sections.get("HEADER", []))
    version = header.get("$ACADVER", [None])[0]
    if version not in ENTITIES:
        return [], problems + [f"is of an unexpected version {version}"]
    if order != SECTIONS[version]:
        problems.append(f"has the sections {order}")
    if version == "AC1015":
        check_2000(header, records, sections, problems)
    check_layers(sections.get("TABLES", []), problems)
    return read_entities(sections.get("ENTITIES", [])[1:], ENTITIES[version], problems), problems


def read_header(records):
    header = {}
    name = None
    for code, value in records[0][1] if records else []:
        if code == 9:
            name = value
            header[name] = []
        elif name:
            header[name].append(value)
    return header


def check_2000(header, records, sections, problems):
    if header.get("$INSUNITS") != ["4"]:
        problems.append("does not say millimeters in $INSUNITS")
    if header.get("$MEASUREMENT") != ["1"]:
        problems.append("does not say metric in $MEASUREMENT")
    handles = {}
    owners = []
    for kind, groups in records:
        if kind in ("SECTION", "ENDSEC", "ENDTAB", "EOF"):
            continue
        handle = first(groups, 105 if kind == "DIMSTYLE" else 5)
        if handle is None:
            problems.append(f"{kind} has no handle")
            continue
        if handle in handles:
            problems.append(f"handle {handle} is used by {handles[handle]} and {kind}")
        handles[handle] = kind
        owners.append((kind, first(groups, 330)))
        if kind not in ("DICTIONARY",) and not any(code == 100 for code, _ in groups):
            problems.append(f"{kind} {handle} has no subclass marker")
    for kind, owner in owners:
        if owner != "0" and owner not in handles:
            problems.append(f"{kind} is owned by the missing object {owner}")
    seed = header.get("$HANDSEED", ["0"])[0]
    if int(seed, 16) <= max(int(handle, 16) for handle in handles):
        problems.append("$HANDSEED is not above every handle")
    tables = {first(groups, 2) for kind, groups in sections.get("TABLES", []) if kind == "TABLE"}
    if tables != TABLES_2000:
        problems.append(f"lacks tables {TABLES_2000 - tables}")
    spaces = [first(groups, 2) for kind, groups in sections.get("BLOCKS", []) if kind == "BLOCK"]
    if spaces != ["*Model_Space", "*Paper_Space"]:
        problems.append(f"has the blocks {spaces}")
    model = next((first(groups, 5) for kind, groups in sections.get("TABLES", [])
                  if kind == "BLOCK_RECORD" and first(groups, 2) == "*Model_Space"), None)
    for kind, groups in sections.get("ENTITIES", [])[1:]:
        if first(groups, 330) != model:
            problems.append(f"{kind} is not in model space")


def check_layers(records, problems):
    layers = {first(groups, 2): int(first(groups, 62)) for kind, groups in records if kind == "LAYER"}
    for name, color in LAYERS.items():
        if layers.get(name) != color:
            problems.append(f"layer {name} has color {layers.get(name)}")


def read_entities(records, allowed, problems):
    shapes = []
    pending = None
    for kind, groups in records:
        if kind not in allowed:
            problems.append(f"holds a {kind}, which cutters read badly")
            continue
        layer = first(groups, 8)
        if layer not in LAYERS or first(groups, 62) != str(LAYERS[layer]):
            problems.append(f"{kind} is on layer {layer} with color {first(groups, 62)}")
        if kind == "POLYLINE":
            pending = (layer, int(first(groups, 70, "0")) & 1, [])
        elif kind == "VERTEX":
            pending[2].append((number(groups, 10), number(groups, 20), float(first(groups, 42, "0"))))
        elif kind == "SEQEND":
            shapes.append(polyline(layer, pending[1], pending[2], problems))
            pending = None
        else:
            shapes.append(single(kind, layer, groups, problems))
    return join_loose(shapes, problems)


def single(kind, layer, groups, problems):
    if kind == "LWPOLYLINE":
        corners = []
        for code, value in groups:
            if code == 10:
                corners.append([float(value), None, 0.0])
            elif code == 20:
                corners[-1][1] = float(value)
            elif code == 42:
                corners[-1][2] = float(value)
        if int(first(groups, 90)) != len(corners):
            problems.append("LWPOLYLINE counts its corners wrong")
        return polyline(layer, int(first(groups, 70)) & 1, corners, problems)
    center = (number(groups, 10), number(groups, 20))
    if kind == "LINE":
        return shape(kind, layer, False, [center, (number(groups, 11), number(groups, 21))], 1)
    radius = number(groups, 40)
    if kind == "CIRCLE":
        return shape(kind, layer, True, arc_points(center, radius, 0.0, 2 * math.pi), 1)
    start, end = math.radians(number(groups, 50)), math.radians(number(groups, 51))
    sweep = (end - start) % (2 * math.pi)
    begin = (center[0] + radius * math.cos(start), center[1] + radius * math.sin(start))
    return shape(kind, layer, False, [begin] + arc_points(center, radius, start, sweep), 1)


def polyline(layer, closed, corners, problems):
    if len(corners) < 2:
        problems.append("holds a polyline of fewer than two corners")
        return shape("POLYLINE", layer, True, [(0.0, 0.0)], 1)
    points = [tuple(corners[0][:2])]
    for a, b in zip(corners, corners[1:] + corners[:1] if closed else corners[1:]):
        points.extend(bulge_points(tuple(a[:2]), tuple(b[:2]), a[2]))
    if closed:
        points.pop()
    return shape("POLYLINE", layer, bool(closed), points, len(corners) - (0 if closed else 1))


def shape(kind, layer, closed, points, count):
    return {"kind": kind, "layer": layer, "closed": closed, "points": points, "segments": count}


def join_loose(shapes, problems):
    """Lines and arcs written one after another make one path when each starts where the last ended."""
    joined = []
    run = None
    for item in shapes:
        if item["kind"] not in ("LINE", "ARC"):
            run = None
            joined.append(item)
            continue
        if run is None or run["layer"] != item["layer"] or not attach(run, item):
            run = dict(item, points=list(item["points"]))
            joined.append(run)
        if len(run["points"]) > 2 and distance(run["points"][0], run["points"][-1]) < 2e-4:
            run["points"].pop()
            run["closed"] = True
            run = None
    return joined


def attach(run, item):
    points = item["points"]
    for tail, chain in ((run["points"][-1], run["points"]),):
        for candidate in (points, points[::-1]):
            if distance(tail, candidate[0]) < 2e-4:
                chain.extend(candidate[1:])
                run["segments"] += 1
                return True
    # The first piece of a run may itself have been an arc written backwards.
    if run["segments"] == 1:
        run["points"].reverse()
        for candidate in (points, points[::-1]):
            if distance(run["points"][-1], candidate[0]) < 2e-4:
                run["points"].extend(candidate[1:])
                run["segments"] += 1
                return True
        run["points"].reverse()
    return False
