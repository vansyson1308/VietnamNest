"""Finds texts left in English among what the scenarios saw on screen.

The same rule as the window tests: a word of the original English texts that no Vietnamese translation uses.
"""

import json
import re
from pathlib import Path

CATALOG = Path(__file__).resolve().parents[2] / "src" / "OpenNest.Localization" / "vi"
LETTERS = re.compile(r"(?<![^\W\d_])[A-Za-z]{3,}(?![^\W\d_])")
# Placeholders, addresses and file names.
HIDDEN = re.compile(r"[A-Z]:\\\S*|\{\d[^}]*\}|https?://\S+|\S+\.\w{2,4}\b|&")
# Said by Windows and .NET for window buttons, scroll bars and table rows; follows the language of Windows.
WINDOWS_OWN = re.compile(
    r"^(Close|Minimize|Maximize|Restore|System|Vertical|Horizontal|Position|Top Row|(Line|Page) (up|down)"
    r"|(Column|Page|Line) (left|right)|Title ?Bar|Status ?Bar|Open|(.* )?Row \d+(, Not sorted\.)?|Document Window"
    r"|Application|Desktop)$")


def words(text):
    return {word.lower() for word in LETTERS.findall(HIDDEN.sub(" ", text))}


def english_words():
    english, allowed = set(), {"opennest", "vietnamnest", "polyline"}
    for path in CATALOG.glob("*.json"):
        catalog = json.loads(path.read_text("utf-8"))
        for texts in [catalog.get("texts", {}), *catalog.get("in", {}).values()]:
            for original, translated in texts.items():
                english |= words(original)
                allowed |= words(translated or "")
    return english - allowed


def left_in_english(texts, known=None):
    """The texts with an English word, Windows' own ones left out."""
    known = known if known is not None else english_words()
    return sorted(text for text in texts if words(text) & known and not WINDOWS_OWN.match(text))
