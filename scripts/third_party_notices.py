#!/usr/bin/env python3
"""Writes THIRD-PARTY-NOTICES.txt: every library the app ships, its copyright and its license.

Reads what the build really restored, so a new or updated library is never missed. It stops when a
library has no license it can show, or is a version this product must not ship (see PINNED).
Needs only Python and a finished `dotnet restore` or publish of the app.

    python scripts/third_party_notices.py src/OpenNest/obj/project.assets.json THIRD-PARTY-NOTICES.txt
"""

import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TEXTS = ROOT / "scripts" / "licenses"
FONT_LICENSE = ROOT / "src" / "OpenNest.Reporting" / "Fonts" / "LICENSE.txt"
RUNTIME = "win-x64"
LINE = "=" * 78

# PDFsharp and MigraDoc 6.5 and later are AGPL or paid. SixLabors.Fonts 2 and later has a license that
# asks companies to pay. Read the new license before changing either line.
PINNED = {"pdfsharp-migradoc": "6.2.4", "pdfsharp": "6.2.4", "sixlabors.fonts": "1.0."}

# Microsoft's libraries of .NET itself, whose license and notices stand once at the end.
RUNTIME_PACKS = {f"microsoft.netcore.app.runtime.{RUNTIME}", f"microsoft.windowsdesktop.app.runtime.{RUNTIME}"}

HEADER = """VietnamNest: các phần mềm và phông chữ của bên khác có trong bộ cài này

VietnamNest dựa trên OpenNest và dùng các thư viện dưới đây. Mỗi phần thuộc về chủ của nó và
theo giấy phép của nó; giấy phép được chép nguyên văn bằng tiếng Anh.
"""


def packages(assets):
    """(folder, is_runtime_pack) of every package with a file that ships, in name order."""
    folders = [Path(folder) for folder in assets["packageFolders"]]
    target = next((t for name, t in assets["targets"].items() if name.endswith("/" + RUNTIME)), None)
    if target is None:
        sys.exit(f"The app was not restored for {RUNTIME}.")
    shipped = set()
    for name, entry in target.items():
        files = [path for kind in ("runtime", "native", "resource") for path in entry.get(kind, {})]
        if entry["type"] == "package" and any(not path.endswith("_._") for path in files):
            shipped.add(name.lower())
    found = [(locate(folders, *name.split("/")), False) for name in sorted(shipped)]
    for framework in assets["project"]["frameworks"].values():
        for pack in framework.get("downloadDependencies", []):
            if pack["name"].lower() in RUNTIME_PACKS:
                version = re.match(r"\[([^,\]]+)", pack["version"]).group(1)
                found.append((locate(folders, pack["name"].lower(), version), True))
    return found


def locate(folders, name, version):
    for folder in folders:
        if (folder / name / version).is_dir():
            return folder / name / version
    sys.exit(f"{name} {version} is not in {', '.join(map(str, folders))}.")


def metadata(folder):
    root = ET.parse(next(folder.glob("*.nuspec"))).getroot()
    values = {}
    for element in root.iter():
        tag = element.tag.rsplit("}", 1)[-1]
        if tag in ("id", "version", "authors", "copyright", "projectUrl", "licenseUrl", "license"):
            values.setdefault(tag, (element.text or "").strip())
            if tag == "license":
                values["licenseType"] = element.get("type")
    return values


def read(path):
    return path.read_bytes().decode("utf-8-sig", errors="replace").replace("\r\n", "\n").strip()


def license_text(folder, info):
    """The package's own license and notice files, else the standard text of the license it names."""
    own = [path for path in sorted(folder.iterdir())
           if re.match(r"(license|licence|notice|third-?party-?notices?)(\..*)?$", path.name, re.I)]
    if info.get("licenseType") == "file":
        named = folder / info["license"].replace("\\", "/")
        own = [named] + [path for path in own if path != named]
    if own:
        return "\n\n".join(read(path) for path in own)
    name = info["license"] if info.get("licenseType") == "expression" \
        else info.get("licenseUrl", "").removeprefix("https://licenses.nuget.org/")
    standard = TEXTS / f"{name}.txt"
    if "/" in name or not standard.is_file():
        sys.exit(f"{info['id']} {info['version']}: no license text for '{name or 'nothing'}'. "
                 f"Read its license, and add the text to {TEXTS.relative_to(ROOT)} if it allows selling.")
    return f"{info.get('copyright') or 'Copyright (c) ' + info['authors']}\n\n{read(standard)}"


def check_pin(info):
    wanted = PINNED.get(info["id"].lower())
    if wanted and not info["version"].startswith(wanted):
        sys.exit(f"{info['id']} {info['version']}: this product ships {wanted} only, "
                 "because newer versions have another license. See PINNED in scripts/third_party_notices.py.")


def section(title, text):
    return f"{LINE}\n{title}\n{LINE}\n\n{text}\n"


def main(assets_path, output_path):
    assets = json.loads(Path(assets_path).read_text("utf-8-sig"))
    by_text, runtime_texts = {}, {}
    for folder, is_runtime in packages(assets):
        info = metadata(folder)
        check_pin(info)
        title = f"{info['id']} {info['version']}"
        if info.get("projectUrl") and not is_runtime:
            title += f"\n  {info['projectUrl']}"
        (runtime_texts if is_runtime else by_text).setdefault(license_text(folder, info), []).append(title)
    sections = [section("OpenNest", read(ROOT / "LICENSE"))]
    sections += [section("\n".join(titles), text) for text, titles in by_text.items()]
    sections.append(section("DejaVu Sans", read(FONT_LICENSE)))
    sections += [section("\n".join(titles), text) for text, titles in runtime_texts.items()]
    # The mark at the front tells Notepad on old Windows that this is UTF-8.
    Path(output_path).write_text(HEADER + "\n" + "\n".join(sections), "utf-8-sig", newline="\r\n")
    print(f"{output_path}: {sum(map(len, by_text.values()))} libraries, {len(sections)} sections")
    for title in sorted(title.split("\n")[0] for titles in by_text.values() for title in titles):
        print("  " + title)


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(*sys.argv[1:])
