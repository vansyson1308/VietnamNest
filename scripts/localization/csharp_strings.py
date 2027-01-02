"""Finds the texts in C# source and rewrites the translated ones, without a compiler.

A text is a string literal, an interpolated string, or a chain of them joined by `+`; a chain
that starts with a string folds into one template ("Plate {0} of {1}"), so a translator sees and
reorders the whole sentence. Nothing here knows about a language: localize.py holds the catalog.
"""

from dataclasses import dataclass, field

KEYWORDS_BEFORE_PATTERN = {"case", "is", "or", "and", "not"}
OPENERS = {"(": ")", "[": "]", "{": "}"}
CLOSERS = set(OPENERS.values())
# A chain operand ends at the first of these outside brackets: all bind looser than `+`.
CHAIN_END = {",", ";", "?", ":", "=>", "==", "!=", "<=", ">=", "&&", "||", "??", "="}
PUNCTUATION = ["??=", "=>", "==", "!=", "<=", ">=", "&&", "||", "??", "++", "--", "+=", "-=",
               "*=", "/=", "%=", "|=", "&=", "^=", "::", "?.", "..", "->"]


class SourceError(Exception):
    pass


@dataclass
class Token:
    kind: str  # word, number, char, string, punct
    start: int
    end: int
    text: str
    # string: [("text", value) | ("hole", start, end, alignment, format)]; holes index the source
    parts: list = None
    interpolated: bool = False


@dataclass
class Text:
    """One translatable expression: source[start:end] evaluates to the filled-in template."""
    start: int
    end: int
    key: str
    args: list          # (start, end) source ranges, one per placeholder
    line: int
    first: int = 0      # token indexes
    last: int = 0
    interpolated: bool = False
    context: str = ""
    skip: str = ""      # why it must not be replaced, when it must not
    const: str = ""     # "member" or "local" for a const declaration's value
    const_at: int = -1  # the `const` token's index
    attribute: str = ""  # the attribute it is an argument of
    previous: str = ""  # the token before it
    argument: tuple = ("", 0)  # the call it is in, and which argument
    provider: object = None  # source range of a format provider argument before it, or its text
    inner: list = field(default_factory=list)


ESCAPES = {"n": "\n", "r": "\r", "t": "\t", "0": "\0", "a": "\a", "b": "\b", "f": "\f", "v": "\v",
           "\\": "\\", "\"": "\"", "'": "'", "e": "\x1b"}


class Lexer:
    def __init__(self, source):
        self.s = source
        self.n = len(source)

    def tokens(self, start=0, end=None, stop_at_hole_end=False):
        """Tokens of source[start:end]; with stop_at_hole_end, up to an interpolation hole's end."""
        s, i, end = self.s, start, self.n if end is None else end
        found, depth = [], 0
        line_start = True
        while i < end:
            c = s[i]
            if c == "\n":
                line_start = True
                i += 1
                continue
            if c in " \t\r\ufeff\u00a0":
                i += 1
                continue
            if c == "#" and line_start and not stop_at_hole_end:
                j = s.find("\n", i)
                i = end if j < 0 else j
                continue
            line_start = False
            if s.startswith("//", i):
                j = s.find("\n", i)
                i = end if j < 0 else j
                continue
            if s.startswith("/*", i):
                j = s.find("*/", i)
                if j < 0:
                    raise SourceError(f"comment opened at {i} never ends")
                i = j + 2
                continue
            if c == "'":
                j = i + 1
                while s[j] != "'":
                    j += 2 if s[j] == "\\" else 1
                found.append(Token("char", i, j + 1, s[i:j + 1]))
                i = j + 1
                continue
            token = self.string(i)
            if token:
                found.append(token)
                i = token.end
                continue
            if c.isalpha() or c == "_" or c == "@":
                j = i + 1
                while j < end and (s[j].isalnum() or s[j] == "_"):
                    j += 1
                found.append(Token("word", i, j, s[i:j]))
                i = j
                continue
            if c.isdigit():
                j = i + 1
                while j < end and (s[j].isalnum() or s[j] == "_" or (s[j] == "." and j + 1 < end and s[j + 1].isdigit())):
                    j += 1
                found.append(Token("number", i, j, s[i:j]))
                i = j
                continue
            if stop_at_hole_end and depth == 0 and (c in ":}," and not s.startswith("::", i)):
                return found, i
            punct = next((p for p in PUNCTUATION if s.startswith(p, i)), c)
            if punct in OPENERS:
                depth += 1
            elif punct in CLOSERS:
                depth -= 1
            found.append(Token("punct", i, i + len(punct), punct))
            i += len(punct)
        if stop_at_hole_end:
            raise SourceError(f"interpolation hole opened at {start} never ends")
        return found, i

    def string(self, i):
        s = self.s
        j, dollars, verbatim = i, 0, False
        while j < self.n and s[j] in "$@":
            if s[j] == "$":
                dollars += 1
            else:
                verbatim = True
            j += 1
        if j >= self.n or s[j] != '"':
            return None
        quotes = 0
        while j + quotes < self.n and s[j + quotes] == '"':
            quotes += 1
        if quotes >= 3:
            return self.raw(i, j, quotes, dollars)
        return self.quoted(i, j + 1, dollars > 0, verbatim)

    def quoted(self, start, i, interpolated, verbatim):
        s, parts, text = self.s, [], []
        while True:
            if i >= self.n:
                raise SourceError(f"string opened at {start} never ends")
            c = s[i]
            if c == '"':
                if verbatim and s.startswith('""', i):
                    text.append('"')
                    i += 2
                    continue
                i += 1
                break
            if c == "\\" and not verbatim:
                value, i = self.escape(i)
                text.append(value)
                continue
            if interpolated and c in "{}":
                if s[i + 1] == c:
                    text.append(c)
                    i += 2
                    continue
                if c == "}":
                    raise SourceError(f"stray }} in the string at {start}")
                if text:
                    parts.append(("text", "".join(text)))
                    text = []
                hole, i = self.hole(i + 1, 1, verbatim)
                parts.append(hole)
                continue
            text.append(c)
            i += 1
        if text or not parts:
            parts.append(("text", "".join(text)))
        return Token("string", start, i, s[start:i], parts, interpolated)

    def escape(self, i):
        s, c = self.s, self.s[i + 1]
        if c in "uU":
            size = 4 if c == "u" else 8
            return chr(int(s[i + 2:i + 2 + size], 16)), i + 2 + size
        if c == "x":
            j = i + 2
            while j < i + 6 and s[j] in "0123456789abcdefABCDEF":
                j += 1
            return chr(int(s[i + 2:j], 16)), j
        return ESCAPES[c], i + 2

    def hole(self, i, braces, verbatim):
        s, start = self.s, i
        _, i = self.tokens(i, stop_at_hole_end=True)
        expression, alignment, layout = (start, i), "", ""
        if s[i] == ",":
            j = i + 1
            while s[j] not in ":}":
                j += 1
            alignment, i = s[i + 1:j].strip(), j
        if s[i] == ":":
            j, value = i + 1, []
            while s[j] != "}":
                if s[j] == "\\" and not verbatim:
                    text, j = self.escape(j)
                    value.append(text)
                else:
                    value.append(s[j])
                    j += 1
            layout, i = "".join(value), j
        if s[i:i + braces] != "}" * braces:
            raise SourceError(f"interpolation hole at {start} ends oddly")
        return ("hole", *expression, alignment, layout), i + braces

    def raw(self, start, i, quotes, dollars):
        s, fence = self.s, '"' * quotes
        i += quotes
        parts, text = [], []
        body = i
        while True:
            if i >= self.n:
                raise SourceError(f"raw string opened at {start} never ends")
            if s.startswith(fence, i):
                while s.startswith(fence, i + 1):
                    text.append('"')
                    i += 1
                break
            if dollars and s.startswith("{" * dollars, i):
                if text:
                    parts.append(("text", "".join(text)))
                    text = []
                hole, i = self.hole(i + dollars, dollars, True)
                parts.append(hole)
                continue
            text.append(s[i])
            i += 1
        if text or not parts:
            parts.append(("text", "".join(text)))
        end = i + quotes
        if "\n" in s[body:i]:
            line = s.rfind("\n", 0, i) + 1
            parts = dedent(parts, s[line:i])
        return Token("string", start, end, s[start:end], parts, dollars > 0)


def dedent(parts, indent):
    """A multi-line raw string's value: the closing fence's indent off every line."""
    fixed = []
    for index, part in enumerate(parts):
        if part[0] != "text":
            fixed.append(part)
            continue
        value = part[1]
        if index == 0:
            value = value[value.index("\n"):]
        value = value.replace("\n" + indent, "\n")
        if index == 0:
            value = value[1:]
        if index == len(parts) - 1:
            value = value[:value.rindex("\n")] if "\n" in value else ""
        fixed.append(("text", value))
    return fixed


def template(parts, args):
    """The composite format text of a string's parts; its holes' ranges are added to args."""
    out = []
    for part in parts:
        if part[0] == "text":
            out.append(part[1].replace("{", "{{").replace("}", "}}"))
        else:
            _, start, end, alignment, layout = part
            out.append("{" + str(len(args)) + ("," + alignment if alignment else "")
                       + (":" + layout if layout else "") + "}")
            args.append((start, end))
    return "".join(out)


class SourceTexts:
    """All texts of one C# file, with what surrounds each."""

    def __init__(self, source):
        self.source = source
        self.lexer = Lexer(source)
        tokens, _ = self.lexer.tokens()
        self.attribute_names = self.names_in_attributes(tokens)
        self.texts = self.scan(tokens)

    def scan(self, tokens):
        enclosing = self.enclosing(tokens)
        texts, i = [], 0
        while i < len(tokens):
            if tokens[i].kind != "string":
                i += 1
                continue
            text, i = self.chain(tokens, i)
            self.describe(text, tokens, enclosing)
            for start, end in text.args:
                inner, _ = self.lexer.tokens(start, end)
                text.inner.extend(self.scan(inner))
            texts.append(text)
        return texts

    @staticmethod
    def enclosing(tokens):
        """For each token, the index of the bracket it is directly inside, or -1."""
        stack, result = [], []
        for index, token in enumerate(tokens):
            if token.text in CLOSERS and token.kind == "punct" and stack:
                stack.pop()
            result.append(stack[-1] if stack else -1)
            if token.text in OPENERS and token.kind == "punct":
                stack.append(index)
        return result

    def chain(self, tokens, first):
        """The `+` chain from a string: strings and the operands between them."""
        args, pieces, i = [], [], first
        last = first
        plain = True
        if first + 1 < len(tokens) and tokens[first + 1].text in (".", "[", "?."):
            token = tokens[first]
            key = template(token.parts, args)
            if not args:
                key = key.replace("{{", "{").replace("}}", "}")
            line = self.source.count("\n", 0, token.start) + 1
            return Text(token.start, token.end, key, args, line, first, first, token.interpolated), first + 1
        while True:
            token = tokens[i] if i < len(tokens) else None
            after = tokens[i + 1].text if i + 1 < len(tokens) else ""
            if token is not None and token.kind == "string" and after not in (".", "[", "?."):
                pieces.append(template(token.parts, args))
                plain = plain and not token.interpolated
                end = i
            else:
                end = self.operand(tokens, i)
                if end < i:
                    break
                pieces.append("{" + str(len(args)) + "}")
                args.append((tokens[i].start, tokens[end].end))
                plain = False
            last = end
            if end + 1 < len(tokens) and tokens[end + 1].text == "+":
                i = end + 2
                continue
            break
        # Operands after the last string add nothing to translate: leave them outside.
        while last > first and tokens[last].kind != "string" and pieces[-1].startswith("{") and pieces[-1][1:-1].isdigit():
            start = args.pop()[0]
            pieces.pop()
            last = next(k for k, t in enumerate(tokens) if t.start == start) - 2
        key = "".join(pieces)
        if not args:
            key = key.replace("{{", "{").replace("}}", "}")
        text = Text(tokens[first].start, tokens[last].end, key, args,
                    self.source.count("\n", 0, tokens[first].start) + 1, first, last, not plain)
        return text, last + 1

    @staticmethod
    def operand(tokens, i):
        depth, j = 0, i
        while j < len(tokens):
            token = tokens[j]
            if token.kind == "punct":
                if token.text in OPENERS:
                    depth += 1
                elif token.text in CLOSERS:
                    if depth == 0:
                        break
                    depth -= 1
                elif depth == 0 and (token.text in CHAIN_END or token.text == "+"):
                    break
            elif depth == 0 and token.kind == "word" and token.text in ("is", "as", "with", "switch", "when"):
                break
            j += 1
        return j - 1

    def describe(self, text, tokens, enclosing):
        before = tokens[text.first - 1] if text.first else None
        before2 = tokens[text.first - 2] if text.first > 1 else None
        after = tokens[text.last + 1] if text.last + 1 < len(tokens) else None
        opener = enclosing[text.first]
        previous, following = before.text if before else "", after.text if after else ""
        call = self.call_name(tokens, opener)
        target = self.target(tokens, text.first)
        text.previous = previous
        text.argument = (call, sum(1 for t, e in zip(tokens[:text.first], enclosing) if e == opener and t.text == ","))
        text.context = f"{target} =" if target else f"{call}()" if call else previous

        if call in ("S", "F") and opener > 2 and tokens[opener - 3].text == "Tr":
            text.skip = "explicit lookup"
        elif previous in KEYWORDS_BEFORE_PATTERN or following == "=>" or (following == "or") or previous == "goto":
            text.skip = "pattern"
        elif previous == "[" and following == "]" and self.is_element_access(tokens, text.first - 1, text.last + 1):
            text.skip = "key"
        elif self.in_attribute(tokens, enclosing, text.first):
            text.skip = "attribute"
            text.attribute = call
        elif previous == "=" and opener >= 0 and tokens[opener].text == "(" and text.first > 3 \
                and tokens[text.first - 3].kind in ("word", "punct") \
                and tokens[text.first - 3].text in ("string", "?", "object"):
            text.skip = "default value"
        elif previous in ("==", "!=") or following in ("==", "!="):
            other = tokens[text.first - 2] if previous in ("==", "!=") else tokens[text.last + 2]
            if not (other.kind == "word" and other.text == "Text"):
                text.skip = "comparison"
        elif text.interpolated and call in ("Create", "Invariant", "AppendFormat") or (
                text.interpolated and call in ("Append", "AppendLine") and previous == ","):
            if call == "Invariant":
                text.provider = "global::System.Globalization.CultureInfo.InvariantCulture"
            elif previous == ",":
                text.provider = (tokens[opener + 1].start, tokens[text.first - 2].end)

        const = self.const(tokens, text.first, enclosing)
        if const >= 0 and not text.skip:
            modifiers = {"private", "public", "internal", "protected"}
            around = {t.text for t in tokens[max(0, const - 3):const + 2]}
            text.const = "member" if around & modifiers else "local"
            text.const_at = const
            if tokens[const + 2].text in self.attribute_names:
                text.skip = "constant in an attribute"

    @staticmethod
    def call_name(tokens, opener):
        if opener < 1 or tokens[opener].text != "(":
            return ""
        i = opener - 1
        if tokens[i].text == ">":
            depth = 0
            while i > 0:
                depth += {">": 1, "<": -1}.get(tokens[i].text, 0)
                i -= 1
                if depth == 0:
                    break
        return tokens[i].text if tokens[i].kind == "word" else ""

    @staticmethod
    def target(tokens, first):
        """The member a text is assigned to, looking back over `cond ? a :`."""
        i, depth = first - 1, 0
        while i >= 0:
            t = tokens[i]
            if t.text in CLOSERS and t.kind == "punct":
                depth += 1
            elif t.text in OPENERS and t.kind == "punct":
                if depth == 0:
                    return ""
                depth -= 1
            elif depth == 0 and t.text in (";", ",", "return"):
                return ""
            elif depth == 0 and t.text in ("=", "+=", "??="):
                return tokens[i - 1].text if i else ""
            i -= 1
        return ""

    @staticmethod
    def is_element_access(tokens, opener, closer):
        before = tokens[opener - 1] if opener else None
        after = tokens[closer + 1].text if closer + 1 < len(tokens) else ""
        if before is not None and (before.kind == "word" and before.text not in ("return", "in") or before.text in (")", "]", "?")):
            return True
        return after == "="

    @staticmethod
    def in_attribute(tokens, enclosing, index):
        i = index
        while True:
            i = enclosing[i]
            if i < 0:
                return False
            if tokens[i].text == "{":
                return False
            if tokens[i].text == "[":
                return SourceTexts.opens_attribute(tokens, enclosing, i)

    @staticmethod
    def opens_attribute(tokens, enclosing, index):
        """Whether the "[" at index starts an attribute list rather than an index or a collection."""
        if index == 0 or tokens[index - 1].text in ("{", "}", ";", "]"):
            return True
        # After a comma only an enum's members carry attributes; elsewhere it is a collection.
        outer = enclosing[index]
        return tokens[index - 1].text == "," and outer >= 0 and tokens[outer].text == "{" \
            and any(t.text == "enum" for t in tokens[max(0, outer - 4):outer])

    @classmethod
    def names_in_attributes(cls, tokens):
        """Identifiers attributes use: a constant among them must stay one."""
        enclosing = cls.enclosing(tokens)
        names = set()
        for index, token in enumerate(tokens):
            if token.text == "[" and token.kind == "punct" and cls.opens_attribute(tokens, enclosing, index):
                i = index + 1
                while i < len(tokens) and not (tokens[i].text == "]" and enclosing[i] == enclosing[index]):
                    if tokens[i].kind == "word":
                        names.add(tokens[i].text)
                    i += 1
        return names

    @staticmethod
    def const(tokens, first, enclosing):
        i = first - 1
        while i >= 0 and tokens[i].text not in (";", "{", "}"):
            if tokens[i].text == "const":
                return i
            i -= 1
        return -1


def literal(value):
    """A regular C# string literal with this value."""
    out = []
    for c in value:
        if c in "\\\"":
            out.append("\\" + c)
        elif c in "\n\r\t\0":
            out.append({"\n": "\\n", "\r": "\\r", "\t": "\\t", "\0": "\\0"}[c])
        elif ord(c) < 32 or c in "\u2028\u2029\u0085":
            out.append(f"\\u{ord(c):04x}")
        else:
            out.append(c)
    return '"' + "".join(out) + '"'


def walk(texts):
    for text in texts:
        yield text
        yield from walk(text.inner)
