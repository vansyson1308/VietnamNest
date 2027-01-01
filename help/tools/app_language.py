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
        start, end = ("^" if pattern.startswith("^") else ""), ("$" if exact else "")
        return f"{start}(?:{'|'.join([re.escape(literal), *sorted(s for s in shown if s)])}){end}"


def _numbered(text):
    """Digits in a text as {0}, {1}... placeholders."""
    parts = iter(range(99))
    return re.sub(r"\d+", lambda _: "{" + str(next(parts)) + "}", text)
