#!/usr/bin/env python3
"""Keeps the app's Vietnamese in a catalog beside the English source.

The source stays as upstream wrote it. A build rewrites a copy of it under obj/, where every
text in the catalog becomes a lookup, so merging upstream never meets a translated line.
docs/localization.md explains the catalog and the merge routine.

    python scripts/localization/localize.py check               # what CI runs
    python scripts/localization/localize.py todo > todo.json    # new or changed texts to translate
    python scripts/localization/localize.py rewrite <project dir> <out dir> <list file>
"""

import argparse
import collections
import json
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import csharp_strings as cs  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
SRC = REPO / "src"
CATALOG = SRC / "OpenNest.Localization" / "vi"
# The desktop app and everything it shows text from. Servers, MCP and command lines stay English.
PROJECTS = ["OpenNest", "OpenNest.Core", "OpenNest.Data", "OpenNest.Desktop", "OpenNest.Engine",
            "OpenNest.IO", "OpenNest.Reporting", "Posts/OpenNest.Posts.AmadaAmncF",
            "Posts/OpenNest.Posts.Cincinnati", "Posts/OpenNest.Posts.CincinnatiCIFiber",
            "Posts/OpenNest.Posts.GravographIS", "Posts/OpenNest.Posts.HyperthermPhoenix"]
# Assigned names, not shown text.
NAME_TARGETS = {"Name", "DataPropertyName", "ValueMember", "DisplayMember", "ImageKey", "FileName",
                "Format", "DefaultExt", "FamilyName", "HelpKeyword", "RemnantEngineName"}
# Attributes whose text the app shows; the code that reads them looks the text up itself.
SHOWN_ATTRIBUTES = {"DisplayName", "Description", "Category", "PostSetting", "PostSettingsSection"}
# English plural endings written apart from their word ("sheet" + "s"): Vietnamese has none.
PLURALS = {"s", "es"}
# (call, argument) pairs that take a property or column name, not a shown text.
NAME_ARGUMENTS = {("AddNumberColumn", 0), ("GetObject", 0), ("GetManifestResourceStream", 0)}
# The "in" entry for choices the code stores in English and shows through Tr.Value.
VALUES = "values"
PLACEHOLDER = re.compile(r"(?<!\{)(?:\{\{)*\{(\d+)([^{}]*)\}")
TR = "global::OpenNest.Localization.Tr"


def split_space(key):
    """(leading space, text, trailing space): the catalog holds the text alone."""
    body = key.strip()
    if not body:
        return key, "", ""
    start = key.index(body[0])
    return key[:start], key[start:start + len(body)], key[start + len(body):]


def source_files(project):
    for path in sorted((SRC / project).rglob("*.cs")):
        parts = path.relative_to(SRC / project).parts
        # Product/ is this edition's own code, written in Vietnamese; Translated/ shows no text.
        if not {"obj", "bin", "Product", "Translated"} & set(parts):
            yield path


def read_source(path):
    return path.read_bytes().decode("utf-8-sig")


class Catalog:
    """vi/*.json: {"texts": {en: vi}, "in": {file name: {en: vi}}, "keep": [en, ...]}.

    "in" gives a text another wording in one file; "keep" lists texts that stay English."""

    def __init__(self, folder=CATALOG):
        self.texts, self.by_file, self.keep, self.origin = {}, {}, set(), {}
        self.problems = []
        for path in sorted(folder.glob("*.json")):
            data = json.loads(path.read_text("utf-8"))
            for en, vi in data.get("texts", {}).items():
                if self.texts.get(en, vi) != vi:
                    self.problems.append(f"{path.name}: {en!r} is also translated in {self.origin[en]}")
                self.texts[en], self.origin[en] = vi, path.name
            for name, texts in data.get("in", {}).items():
                self.by_file.setdefault(name, {}).update(texts)
            self.keep.update(data.get("keep", []))

    def find(self, key, file_name):
        """(vietnamese, context) or None. "in" may name a folder ("OpenNest.IO/") or a file."""
        body = split_space(key)[1]
        own = self.by_file.get(file_name, {})
        if body in own:
            return (own[body], file_name) if own[body] is not None else None
        return (self.texts[body], None) if body in self.texts else None


def has_words(text):
    return re.search(r"[A-Za-z]{2,}", PLACEHOLDER.sub("", text)) is not None


def rewrite(source, catalog, file_name):
    """The source with every translated text turned into a lookup, on the same lines."""
    edits = []
    for text in cs.SourceTexts(source).texts:
        collect(source, text, catalog, file_name, edits)
    for start, end, value in sorted(edits, reverse=True):
        source = source[:start] + value + source[end:]
    return source, len(edits)


def collect(source, text, catalog, file_name, edits):
    if not text.skip and is_plural(text):
        edits.append((text.start, text.end, f"{TR}.Plural({cs.literal(text.key)})"))
        return
    found = None if text.skip or name_target(text) else catalog.find(text.key, file_name)
    if not found:
        nested = []
        for inner in text.inner:
            collect(source, inner, catalog, file_name, nested)
        # Inside an interpolation hole the colons of "global::" would start a format.
        edits += [(start, end, f"({value})") for start, end, value in nested]
        return
    context = f", {cs.literal(found[1])}" if found[1] else ""
    key = cs.literal(text.key)
    if text.args:
        args = []
        for start, end in text.args:
            inner = []
            for child in text.inner:
                if start <= child.start < end:
                    collect(source, child, catalog, file_name, inner)
            args.append(apply(source[start:end], start, inner))
        provider = text.provider or ""
        if provider:
            provider = (provider if isinstance(provider, str) else source[slice(*provider)]) + ", "
        value = f"{TR}.F({provider}{key}, new object[] {{ {', '.join(args)} }}{context})"
        if text.provider:
            value = f'$"{{({value})}}"'
    else:
        value = f"{TR}.S({key}{context})"
    original = source[text.start:text.end]
    value += "\n" * max(0, original.count("\n") - value.count("\n"))
    edits.append((text.start, text.end, value))
    if text.const:
        const = cs.Lexer(source).tokens(0, text.start)[0]
        at = max(i for i, t in enumerate(const) if t.text == "const")
        equals = const[-1]
        if text.const == "member":
            edits.append((const[at].start, const[at].end, "static"))
            edits.append((equals.start, equals.end, "=>"))
        else:
            edits.append((const[at].start, const[at].end, ""))


def apply(source, offset, edits):
    for start, end, value in sorted(edits, reverse=True):
        source = source[:start - offset] + value + source[end - offset:]
    return source


def is_plural(text):
    """A bare "s" that a condition adds to a word; "s" for seconds stands in a template."""
    return text.key in PLURALS and text.previous in (":", "?")


def name_target(text):
    return text.argument in NAME_ARGUMENTS or text.context.endswith(" =") and text.context[:-2] in NAME_TARGETS


def unshown(path, text):
    if text.skip == "explicit lookup":
        return text.key.endswith(".cs")  # the file whose wording is wanted
    # The app reads the attributes of its own settings; upstream's posts are not shipped.
    shown_attribute = text.skip == "attribute" and text.attribute in SHOWN_ATTRIBUTES and "Posts" not in path.parts
    return name_target(text) or bool(text.skip) and text.skip != "default value" and not shown_attribute


def occurrences(projects=PROJECTS):
    """Every text with words in the localized projects: {text: [(path, Text, source)]}."""
    found = collections.defaultdict(list)
    for project in projects:
        for path in source_files(project):
            source = read_source(path)
            for text in cs.walk(cs.SourceTexts(source).texts):
                body = split_space(text.key)[1]
                if has_words(body):
                    found[body].append((path, text, source))
    return found


def describe(path, text, source):
    holes = {str(i): source[a:b] for i, (a, b) in enumerate(text.args)}
    return {"at": f"{path.relative_to(SRC).as_posix()}:{text.line}", "use": text.context,
            **({"skip": text.skip} if text.skip else {}), **({"const": text.const} if text.const else {}),
            **({"args": holes} if holes else {})}


def command_todo(_):
    catalog = Catalog()
    todo = []
    for key, uses in sorted(occurrences().items(), key=lambda item: (str(item[1][0][0]), item[1][0][1].line)):
        if key in catalog.texts or key in catalog.keep:
            continue
        if all(unshown(path, text) or key in catalog.by_file.get(path.name, {}) for path, text, _ in uses):
            continue
        todo.append({"en": key, "uses": [describe(*use) for use in uses[:4]], "count": len(uses)})
    json.dump(todo, sys.stdout, ensure_ascii=False, indent=1)
    return 0


def placeholder_problems(en, vi):
    wanted, given = collections.Counter(), collections.Counter()
    for counter, text in ((wanted, en), (given, vi)):
        for index, layout in PLACEHOLDER.findall(text):
            counter[index] += 1
    extra = set(given) - set(wanted)
    if extra:
        yield f"placeholder {{{', '.join(sorted(extra))}}} is not in the English"
    try:
        vi.format(*[Loose()] * 40) if wanted else None
    except (ValueError, IndexError, KeyError) as error:
        yield f"bad format text: {error}"


def plain(text):
    """A label without its access key and the dots of a command that asks for more."""
    return re.sub(r"&(?=\w)", "", text).replace("&&", "&").removesuffix("...").removesuffix("…").strip()


def command_labels(catalog):
    """{English label: its Vietnamese labels}. A label with an access key is the one on the menu."""
    marked, others = {}, {}
    for en, vi in catalog.texts.items():
        if len(en) < 60 and "\n" not in en:
            (marked if re.search(r"&\w", en) else others).setdefault(plain(en), set()).add(plain(vi))
    return {**others, **marked}


def command_problems(texts, labels):
    """Commands a sentence names as "Menu > Command" must carry the names the menus show."""
    words = re.compile(r"(?<=\w)(?=\W|$)|(?<=\W)$")
    for en, vi in texts.items():
        for mark in re.finditer(" > ", en):
            before, after = en[:mark.start()], en[mark.end():]
            menu = next((before[i:] for i in range(len(before)) if before[i:] in labels
                         and (i == 0 or not before[i - 1].isalnum())), None)
            command = next((after[:m.start()] for m in reversed(list(words.finditer(after)))
                            if after[:m.start()] in labels), None)
            for side, label in (("menu", menu), ("command", command)):
                if label is None:
                    continue
                shown = labels[label]
                if not any((f"{name} > " if side == "menu" else f" > {name}") in vi for name in shown):
                    yield f"{en[:90]!r} names the {side} {label!r}, shown as {' or '.join(sorted(shown))}: {vi[:140]!r}"


class Loose:
    def __format__(self, _):
        return ""


def command_pseudo(_):
    """A catalog that marks every text not kept in English, for a build that proves each rewrite compiles."""
    keep = Catalog().keep
    texts = {key: f"«{key}»" for key in occurrences() if key not in keep}
    json.dump({"texts": texts}, sys.stdout, ensure_ascii=False)
    return 0


def own_wording_problems(catalog):
    """A wording for one file that the file no longer has."""
    found = {}
    for project in PROJECTS:
        for path in source_files(project):
            if path.name in catalog.by_file:
                texts = cs.walk(cs.SourceTexts(read_source(path)).texts)
                found.setdefault(path.name, set()).update(split_space(text.key)[1] for text in texts)
    for name, texts in catalog.by_file.items():
        if name == VALUES:
            continue
        if name not in found:
            yield f"by-file.json: no source file is named {name}"
        for en in texts:
            if name in found and en not in found[name]:
                yield f"by-file.json: {name} no longer has {en!r}"


def command_check(_):
    catalog, problems = Catalog(), []
    problems += catalog.problems
    uses = occurrences()
    for en, vi in catalog.texts.items():
        where = catalog.origin[en]
        if en not in uses:
            problems.append(f"{where}: no longer in the source: {en!r}")
            continue
        if en != en.strip() or not isinstance(vi, str) or vi != vi.strip() or not vi:
            problems.append(f"{where}: stray space or empty text: {en!r}")
        templated = any(text.args for _, text, _ in uses[en])
        if templated:
            problems += [f"{where}: {en!r}: {p}" for p in placeholder_problems(en, vi)]
        for path, text, _ in uses[en]:
            if text.skip == "default value":
                problems.append(f"{where}: {en!r} at {path.name}:{text.line} is a default value, which stays English; "
                                "default to null and use ?? in the method")
            if text.skip == "comparison" and en not in catalog.by_file.get(path.name, {}):
                problems.append(f"{where}: {en!r} is compared at {path.name}:{text.line}; "
                                "translate neither side, or give that file its own entry")
    problems += list(command_problems(catalog.texts, command_labels(catalog)))
    problems += own_wording_problems(catalog)
    missing = [key for key, found in uses.items() if key not in catalog.texts and key not in catalog.keep
               and not all(unshown(path, text) or key in catalog.by_file.get(path.name, {}) for path, text, _ in found)]
    for problem in problems:
        print(problem)
    for key in missing[:40]:
        path, text, _ = uses[key][0]
        print(f"not translated: {path.relative_to(SRC).as_posix()}:{text.line}: {key!r}")
    print(f"{len(catalog.texts)} translated, {len(catalog.keep)} kept, {len(missing)} missing, {len(problems)} problems")
    return 1 if problems or missing else 0


def command_rewrite(args):
    """Writes only files that hold a translated text; written.txt pairs each with its copy."""
    catalog, out = Catalog(), Path(args.out)
    written = {}
    project = Path(args.project).resolve()
    for line in Path(args.files).read_text("utf-8-sig").splitlines():
        path = (project / line.strip()).resolve()
        if not line.strip() or not path.is_relative_to(project) or "obj" in path.relative_to(project).parts:
            continue
        source, count = rewrite(read_source(path), catalog, path.name)
        if not count:
            continue
        target = out / path.relative_to(project)
        target.parent.mkdir(parents=True, exist_ok=True)
        content = f'#line 1 "{path}"\n{source}'.encode("utf-8-sig")
        if not target.exists() or target.read_bytes() != content:
            target.write_bytes(content)
        written[target] = path
    for stale in set(out.rglob("*.cs")) - set(written):
        stale.unlink()
    pairs = "".join(f"{original}|{copy}\n" for copy, original in written.items())
    (out / "written.txt").write_text(pairs, "utf-8")
    return 0


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("check").set_defaults(run=command_check)
    commands.add_parser("todo").set_defaults(run=command_todo)
    commands.add_parser("pseudo").set_defaults(run=command_pseudo)
    rewrite_parser = commands.add_parser("rewrite")
    for name in ("project", "out", "files"):
        rewrite_parser.add_argument(name)
    rewrite_parser.set_defaults(run=command_rewrite)
    args = parser.parse_args()
    return args.run(args)


if __name__ == "__main__":
    sys.exit(main())
