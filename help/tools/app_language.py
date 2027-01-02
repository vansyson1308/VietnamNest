"""Finds the app's controls by their English names when it runs in Vietnamese.

Flow files name menus, buttons and windows in English. With OPENNEST_LANGUAGE=vi each name is
looked up in the app's own catalog, so one flow captures the app in either language.
"""

import json
import os
import re
from pathlib import Path

CATALOG = Path(__file__).resolve().parents[2] / "src" / "OpenNest.Localization" / "vi"


def plain(text):
    """A label as UI Automation reads it: no access key, no trailing dots."""
    return re.sub(r"&(?=\w)", "", text).replace("&&", "&").removesuffix("...").removesuffix("…").strip()


class Language:
    def __init__(self, language=None):
        language = language or os.environ.get("OPENNEST_LANGUAGE", "en")
        self.labels = {}
        if language == "vi":
            for path in sorted(CATALOG.glob("*.json")):
                data = json.loads(path.read_text("utf-8"))
                for texts in [data.get("texts", {}), *data.get("in", {}).values()]:
                    for en, vi in texts.items():
                        if vi:
                            self.labels.setdefault(plain(en), set()).add(plain(vi))

    def label(self, text):
        """The labels an English one may have on screen, numbers in it kept. Windows' own dialogs
        keep theirs, so the English one is among them."""
        if not isinstance(text, str) or not self.labels:
            return text
        found = set(self.labels.get(plain(text), ()))
        numbers = re.findall(r"\d+", text)
        if numbers and not found:
            found = {vi.format(*numbers) for vi in self.labels.get(plain(_numbered(text)), ())}
        # Windows names a table's cell by its column and "Row 2", in its own language.
        cell = re.fullmatch(r"(.+)( Row \d+)", text)
        if cell and not found:
            found = {vi + cell[2] for vi in self.labels.get(cell[1], ())}
        return [*sorted(found), text]

    def title(self, pattern):
        """A title regex that also matches the Vietnamese titles of the same windows."""
        literal = re.sub(r"\\(.)", r"\1", pattern.strip("^$"))
        if not self.labels or re.search(r"[.*+?|()\[\]]", literal):
            return pattern
        exact = pattern.endswith("$")
        shown = set()
        for en, labels in self.labels.items():
            if en == plain(literal) or not exact and en.startswith(literal):
                shown |= {re.escape(vi.split("{")[0].strip() if "{" in vi else vi) for vi in labels}
        shown |= set(self._with_values(literal))
        start, end = ("^" if pattern.startswith("^") else ""), ("$" if exact else "")
        return f"{start}(?:{'|'.join([re.escape(literal), *sorted(s for s in shown if s)])}){end}"

    def _with_values(self, literal):
        """Patterns of the titles "Review {0}" gives "Review Fill Area", and "{0} Settings" gives " Settings"."""
        for en, labels in self.labels.items():
            if en.count("{") != 1 or "{0}" not in en:
                continue
            before, after = en.split("{0}")
            value = literal[len(before):len(literal) - len(after)]
            if literal.strip() == (before + after).strip():
                values = {".*"}
            elif literal.startswith(before) and literal.endswith(after):
                values = {re.escape(vi) for vi in self.labels.get(value, ())}
            else:
                continue
            for vi in labels:
                yield from (re.escape(vi).replace(re.escape("{0}"), shown) for shown in values)


def _numbered(text):
    """Digits in a text as {0}, {1}... placeholders."""
    parts = iter(range(99))
    return re.sub(r"\d+", lambda _: "{" + str(next(parts)) + "}", text)
