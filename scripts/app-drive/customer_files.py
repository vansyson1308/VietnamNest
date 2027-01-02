"""Files like the ones customers send a laser shop, made here so no real one is in the repository."""

from pathlib import Path


def _line(layer, x1, y1, x2, y2):
    return f"0\nLINE\n8\n{layer}\n10\n{x1}\n20\n{y1}\n11\n{x2}\n21\n{y2}\n"


def _circle(layer, x, y, radius):
    return f"0\nCIRCLE\n8\n{layer}\n10\n{x}\n20\n{y}\n40\n{radius}\n"


def _closed(layer, points):
    ends = points[1:] + points[:1]
    return "".join(_line(layer, *a, *b) for a, b in zip(points, ends))


def _dxf(body, units=4):
    return (f"0\nSECTION\n2\nHEADER\n9\n$ACADVER\n1\nAC1015\n9\n$INSUNITS\n70\n{units}\n0\nENDSEC\n"
            f"0\nSECTION\n2\nENTITIES\n{body}0\nENDSEC\n0\nEOF\n")


def _plate(width, height, holes, radius):
    corners = [(0, 0), (width, 0), (width, height), (0, height)]
    return _closed("CAT", corners) + "".join(_circle("CAT", x, y, radius) for x, y in holes)


def write(folder):
    """Good files, files with the faults shops complain about, and files that are not drawings."""
    folder = Path(folder)
    folder.mkdir(parents=True, exist_ok=True)
    bracket = _plate(200, 120, [(20, 20), (180, 20), (180, 100), (20, 100)], 5.5)
    gusset = _closed("0", [(0, 0), (150, 0), (0, 150)]) + _circle("0", 40, 40, 11)
    gap = _line("0", 0, 0, 300, 0) + _line("0", 300, 0, 300, 80) + _line("0", 300, 80, 0, 80) + _line("0", 0, 80, 0, 0.4)
    files = {
        "ban ma thep 5mm x12.dxf": _dxf(bracket),
        "gan tang cung thep 5mm x8.dxf": _dxf(gusset),
        "nap hop inox304 1.5mm x4.dxf": _dxf(_plate(420, 300, [(210, 150)], 60)),
        "thanh ho net thep 5mm.dxf": _dxf(gap),
        "khong ghi gi.dxf": _dxf(_plate(90, 60, [], 1)),
        "file hong.dxf": "0\nSECTION\n2\nENTITIES\n0\nLINE\n10\nabc\n",
        "khong phai ban ve.dxf": "day la mot file chu, khong phai ban ve\n" * 5,
        "rong.dxf": "",
    }
    for name, text in files.items():
        (folder / name).write_text(text, encoding="ascii")
    (folder / "logo hong.svg").write_text("<svg><path d='M0 0 L", encoding="ascii")
    return folder
