#!/usr/bin/env python3
"""Builds the Vietnamese guide of the app: nguon/*.md become plain HTML pages that open without a network.

    python help/vi/build.py                 writes the pages
    python help/vi/build.py --kiem          writes nothing; fails when a page is out of date or wrong
    python help/vi/build.py --anh           takes the pictures listed in nguon/anh.json again, then writes

Only the standard library is used; --anh also needs git, and pdftoppm for pages of a PDF.

A page begins with "Tên:", "Ngắn:" and "Tóm:" lines. Besides the usual headings, lists, tables and links:
    ## Heading {#id}        every second-level heading names its own anchor
    [[Xếp tấm]]             a name on screen; it must be in the app's source exactly so
    ((Ctrl+S))              a key
    >! text    >i text      a warning, a remark
    !! file.png | caption   a picture, then lines of its own up to an empty line:
       cat X Y W H              show only this part
       1 X Y                    number 1 here; the list under the picture explains each number
       o X Y W H                a box around something
Positions are pixels of the whole picture. Marks are drawn over it, never into it.
"""
import argparse
import html
import json
import re
import struct
import subprocess
import sys
import tempfile
import unicodedata
from pathlib import Path

HERE = Path(__file__).resolve().parent
SOURCE = HERE / 'nguon'
PICTURES = HERE / 'anh'
REPOSITORY = HERE.parent.parent

# The side bar, in reading order.
GROUPS = [
    ('Bắt đầu', ['bat-dau']),
    ('Làm hằng ngày', ['lam-bien', 'bao-gia-laser', 'soi-file', 'don-hang', 'duong-lap']),
    ('Máy và xưởng', ['may-cat', 'bang-gia', 'kho-tam-thua', 'xep-nang-cao', 'sao-luu']),
    ('Khi cần', ['hoi-dap', 'loi', 'phim-tat']),
]
ORDER = ['index'] + [name for _, names in GROUPS for name in names]

# Topics of the app (ShopHelp.cs and HelpTopics.cs). Never rename one.
TOPICS = {
    'home': 'index.html',
    'lam-bien': 'lam-bien.html',
    'bao-gia-laser': 'bao-gia-laser.html',
    'soi-file': 'soi-file.html',
    'may-cat': 'may-cat.html',
    'dao-va-z0': 'may-cat.html#dao',
    'don-hang': 'don-hang.html',
    'kho-tam-thua': 'kho-tam-thua.html',
    'bang-gia': 'bang-gia.html',
    'gia-von': 'bang-gia.html#lai-lo',
    'thong-tin-xuong': 'bat-dau.html#thong-tin',
    'duong-lap': 'duong-lap.html',
    'ban-quyen': 'hoi-dap.html#ban-quyen',
    'loi': 'loi.html',
    'first-nest': 'xep-nang-cao.html#lam-thu',
    'import-drawings': 'xep-nang-cao.html#nhap',
    'auto-nest': 'xep-nang-cao.html#xep',
    'post': 'xep-nang-cao.html#xuat',
    'support-grid': 'xep-nang-cao.html#gian-do',
    'sheet-cutoff': 'xep-nang-cao.html#duong-xa',
    'trim-extend-cutoff': 'xep-nang-cao.html#duong-xa',
    'cost-estimate': 'xep-nang-cao.html#du-toan',
    'cut-time': 'xep-nang-cao.html#du-toan',
    'shop-rates': 'xep-nang-cao.html#du-toan',
    'part-labels': 'xep-nang-cao.html#tem',
}

# Words docs/vietnamese-terms.md keeps out of everything a shop reads.
UNWANTED = re.compile(
    r'\b(vui lòng|xin vui|bạn|quý khách|click|nhấp chuột|người dùng|hệ thống|dữ liệu đầu vào)\b',
    re.I)

faults = []


def fault(where, text):
    faults.append(f'{where}: {text}')


def read(path):
    return path.read_text(encoding='utf-8').replace('\r\n', '\n')


def plain(text):
    """Lower case without accents, as the search box compares words."""
    spread = unicodedata.normalize('NFD', text.lower().replace('đ', 'd'))
    return ''.join(letter for letter in spread if not unicodedata.combining(letter))


# --- Names on screen -------------------------------------------------------------------------------

LITERAL = re.compile(r'"((?:[^"\\\n]|\\.)*)"')


def bare(text):
    """A name as people read it: without the dots, colon and mnemonic mark of its control."""
    return unicodedata.normalize('NFC', text).replace('&', '').strip().rstrip('.…:').strip()


class Names:
    """Every text the app can show, to check that the guide names buttons as they are."""

    def __init__(self):
        self.exact, self.patterns = set(), []
        for folder in ('src/OpenNest/Product', 'src/VietnamNest.Shop'):
            for path in sorted((REPOSITORY / folder).rglob('*.cs')):
                code = '\n'.join(line for line in read(path).split('\n') if not line.lstrip().startswith('//'))
                for text in LITERAL.findall(code):
                    self.add(text)
        for path in sorted((REPOSITORY / 'src/OpenNest.Localization/vi').glob('*.json')):
            self.add_translations(json.loads(read(path)))

    def add_translations(self, entries):
        if isinstance(entries, dict):
            for value in entries.values():
                self.add_translations(value)
        elif isinstance(entries, str):
            self.exact.add(bare(entries))

    def add(self, text):
        if '{' not in text:
            self.exact.add(bare(text.replace('\\"', '"')))
            return
        parts = [re.escape(part) for part in re.split(r'\{[^{}]*\}', bare(text))]
        if max(len(part) for part in parts) > 3:
            self.patterns.append(re.compile('.+'.join(parts)))

    def has(self, name):
        name = bare(name)
        return name in self.exact or any(pattern.fullmatch(name) for pattern in self.patterns)


# --- Text ------------------------------------------------------------------------------------------

class Page:
    def __init__(self, name):
        self.name = name
        self.links, self.anchors, self.pictures, self.screen_names = [], {}, [], []
        self.headings = []
        self.sections = []
        lines = read(SOURCE / f'{name}.md').split('\n')
        self.title, lines = self.field(lines, 'Tên')
        self.short, lines = self.field(lines, 'Ngắn')
        self.summary, lines = self.field(lines, 'Tóm')
        self.body = self.blocks(lines)

    def field(self, lines, label):
        if not lines[0].startswith(f'{label}: '):
            raise SystemExit(f'{self.name}.md: the line "{label}: ..." is missing.')
        return lines[0][len(label) + 2:].strip(), lines[1:]

    def inline(self, text):
        kept = []

        def keep(markup):
            kept.append(markup)
            return f'\0{len(kept) - 1}\0'

        def name(match):
            self.screen_names.append(match[1])
            return keep(f'<b class="nut">{html.escape(match[1])}</b>')

        def link(match):
            self.links.append(match[2])
            address = html.escape(match[2])
            return keep(f'<a href="{address}">') + match[1] + keep('</a>')

        text = re.sub(r'`([^`]+)`', lambda m: keep(f'<code>{html.escape(m[1])}</code>'), text)
        text = re.sub(r'\[\[(.+?)\]\]', name, text)
        text = re.sub(r'\(\((.+?)\)\)', lambda m: keep(f'<kbd>{html.escape(m[1])}</kbd>'), text)
        text = re.sub(r'\[([^\]]+)\]\(([^)]+)\)', link, text)
        text = html.escape(text, quote=False)
        text = re.sub(r'\*\*(.+?)\*\*', r'<strong>\1</strong>', text)
        while '\0' in text:
            text = re.sub(r'\0(\d+)\0', lambda m: kept[int(m[1])], text)
        self.note(text)
        return text

    def note(self, markup):
        """Keeps the words of this section for the search."""
        words = html.unescape(re.sub(r'<[^>]+>', '', markup)).strip()
        if words:
            self.sections[-1][2].append(words)

    def blocks(self, lines):
        self.sections.append(['', self.title, []])
        out, i = [], 0
        while i < len(lines):
            line = lines[i]
            if not line.strip():
                i += 1
            elif match := re.fullmatch(r'(##+) (.+?)(?: \{#([a-z0-9-]+)\})?', line):
                out.append(self.heading(len(match[1]), match[2], match[3]))
                i += 1
            elif line.startswith('!! '):
                block, i = self.take(lines, i + 1, lambda text: text.strip() and not text.startswith('!! '))
                block.insert(0, line)
                out.append(self.picture(block, self.list_after(lines, i)))
            elif match := re.match(r'>([!i]) ', line):
                block, i = self.take(lines, i, lambda text: text.startswith('>'))
                text = ' '.join(re.sub(r'^>[!i]? ?', '', item) for item in block)
                kind, label = {'!': ('canh-bao', 'Chú ý'), 'i': ('meo', 'Nên biết')}[match[1]]
                out.append(f'<p class="o {kind}"><strong class="nhan">{label}</strong> {self.inline(text)}</p>')
            elif line.startswith('|'):
                block, i = self.take(lines, i, lambda text: text.startswith('|'))
                out.append(self.table(block))
            elif re.match(r'(\d+\.|-) ', line):
                block, i = self.take(lines, i, lambda text: re.match(r'(\d+\.|-) |  ', text))
                out.append(self.list(block))
            else:
                block, i = self.take(lines, i, lambda text: text.strip() and not re.match(r'[|#>!]|- |\d+\. ', text))
                if not block:
                    raise SystemExit(f'{self.name}.md: cannot read "{line}"')
                out.append(f'<p>{self.inline(" ".join(block))}</p>')
        return '\n'.join(out)

    @staticmethod
    def take(lines, i, belongs):
        start = i
        while i < len(lines) and belongs(lines[i]):
            i += 1
        return lines[start:i], i

    @staticmethod
    def list_after(lines, i):
        """How many steps the list right under a picture has."""
        while i < len(lines) and not lines[i].strip():
            i += 1
        count = 0
        while i < len(lines) and re.match(r'\d+\. |  ', lines[i]):
            count += bool(re.match(r'\d+\. ', lines[i]))
            i += 1
        return count

    def heading(self, level, text, anchor):
        anchor = anchor or re.sub(r'[^a-z0-9]+', '-', plain(text)).strip('-')
        if anchor in self.anchors:
            fault(self.name, f'two headings are #{anchor}')
        self.anchors[anchor] = text
        self.sections.append([f'#{anchor}', text, []])
        if level == 2:
            self.headings.append((anchor, text))
        return f'<h{level} id="{anchor}">{html.escape(text)}</h{level}>'

    def list(self, lines):
        numbered = lines[0][0].isdigit()
        items = []
        for line in lines:
            if line.startswith('  '):
                items[-1].append(line.strip())
            else:
                items.append([re.sub(r'^(\d+\.|-) ', '', line)])
        tag = 'ol' if numbered else 'ul'
        rows = '\n'.join(f'<li>{self.inline(" ".join(item))}</li>' for item in items)
        return f'<{tag}>\n{rows}\n</{tag}>'

    def table(self, lines):
        rows = [[cell.strip() for cell in re.split(r'(?<!\\)\|', line.strip().strip('|'))] for line in lines]
        head, body = rows[0], rows[2:]
        if any(len(row) != len(head) for row in body):
            fault(self.name, f'a row of the table "{head[0]}" has another number of cells')
        top = ''.join(f'<th>{self.inline(cell)}</th>' for cell in head)
        rest = '\n'.join('<tr>' + ''.join(f'<td>{self.inline(cell)}</td>' for cell in row) + '</tr>' for row in body)
        return f'<div class="bang"><table>\n<tr>{top}</tr>\n{rest}\n</table></div>'

    def picture(self, lines, steps):
        file, _, caption = lines[0][3:].partition(' | ')
        file = file.strip()
        path = PICTURES / file
        self.pictures.append(file)
        if not path.exists():
            fault(self.name, f'anh/{file} is missing')
            return ''
        width, height = struct.unpack('>II', path.read_bytes()[16:24])
        view, marks, numbers = (0, 0, width, height), [], []
        for line in lines[1:]:
            kind, *rest = line.split()
            values = [float(value) for value in rest]
            if kind == 'cat':
                view = values
            elif kind == 'o':
                x, y, w, h = values
                marks.append(f'<rect class="khung" x="{x:g}" y="{y:g}" width="{w:g}" height="{h:g}" rx="8"/>')
            else:
                x, y = values
                numbers.append((int(kind), x, y))
                if not (view[0] <= x <= view[0] + view[2] and view[1] <= y <= view[1] + view[3]):
                    fault(self.name, f'number {kind} on {file} is outside the part shown')
        if [number for number, _, _ in numbers] != list(range(1, len(numbers) + 1)):
            fault(self.name, f'numbers on {file} do not run 1, 2, 3')
        if numbers and steps != len(numbers):
            fault(self.name, f'{file} has {len(numbers)} numbers and the list under it {steps} steps')
        # Numbers stay as large to read when a wide picture is made small to fit the page.
        size = max(1, view[2] / 860)
        for number, x, y in numbers:
            marks.append(f'<g class="so"><circle cx="{x:g}" cy="{y:g}" r="{13 * size:.1f}"/>'
                         f'<text x="{x:g}" y="{y + 5.2 * size:.1f}" font-size="{15 * size:.1f}">{number}</text></g>')
        box = ' '.join(f'{value:g}' for value in view)
        alone = html.escape(caption, quote=True)
        self.note(html.escape(caption))
        return (f'<figure style="max-width:{view[2]:g}px"><svg viewBox="{box}" role="img" aria-label="{alone}">'
                f'<image href="anh/{file}" width="{width}" height="{height}"/>{"".join(marks)}</svg>'
                f'<figcaption>{html.escape(caption)}</figcaption></figure>')


# --- Pages -----------------------------------------------------------------------------------------

def side_bar(pages, current):
    out = []
    for group, names in GROUPS:
        out.append(f'<h2>{group}</h2>\n<ul>')
        for name in names:
            here = ' aria-current="page"' if name == current else ''
            out.append(f'<li><a href="{name}.html"{here}>{html.escape(pages[name].short)}</a></li>')
        out.append('</ul>')
    return '\n'.join(out)


def neighbors(pages, name):
    at = ORDER.index(name)
    out = []
    for step, rel, label in ((-1, 'prev', 'Trang trước'), (1, 'next', 'Trang sau')):
        if 0 <= at + step < len(ORDER):
            other = pages[ORDER[at + step]]
            out.append(f'<a rel="{rel}" href="{other.name}.html"><span>{label}</span>{html.escape(other.short)}</a>')
    return '\n'.join(out)


def cards(pages):
    """What the first page shows under its own text: every page with one line about it."""
    out = []
    for group, names in GROUPS:
        items = '\n'.join(f'<li><a href="{name}.html"><strong>{html.escape(pages[name].title)}</strong>'
                          f'<span>{html.escape(pages[name].summary)}</span></a></li>' for name in names)
        out.append(f'<h2>{group}</h2>\n<ul class="the">\n{items}\n</ul>')
    return '\n'.join(out)


def on_this_page(page):
    if page.name == 'index' or len(page.headings) < 3:
        return ''
    items = '\n'.join(f'<li><a href="#{anchor}">{html.escape(text)}</a></li>' for anchor, text in page.headings)
    return ('<nav class="trong-trang" aria-label="Trong trang này"><p>Trong trang này</p>\n'
            f'<ul>\n{items}\n</ul></nav>\n')


def render(pages, page):
    title = 'Hướng dẫn VietnamNest' if page.name == 'index' else f'{page.title} - Hướng dẫn VietnamNest'
    body = page.body + ('\n' + cards(pages) if page.name == 'index' else '')
    return f'''<!DOCTYPE html>
<html lang="vi">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{html.escape(title)}</title>
<link rel="stylesheet" href="giao-dien.css">
</head>
<body>
<a class="bo-qua" href="#noi-dung">Tới nội dung</a>
<header>
<a class="ten" href="index.html">VietnamNest<span>Hướng dẫn</span></a>
<div class="tim" role="search">
<input id="tim" type="search" placeholder="Tìm, ví dụ: nét hở, Z0, sao lưu"
 aria-label="Tìm trong hướng dẫn" autocomplete="off" spellcheck="false">
<ul id="thay" hidden></ul>
</div>
<button id="nut-in" type="button">In trang này</button>
</header>
<div class="khung-trang">
<nav class="muc-luc" aria-label="Mục lục">
{side_bar(pages, page.name)}
</nav>
<main id="noi-dung">
<h1>{html.escape(page.title)}</h1>
<p class="tom">{html.escape(page.summary)}</p>
{on_this_page(page)}{body}
<nav class="ke-tiep" aria-label="Trang trước, trang sau">
{neighbors(pages, page.name)}
</nav>
</main>
</div>
<script src="tim-kiem.js"></script>
<script src="trang.js"></script>
</body>
</html>
'''


def search_index(pages):
    rows = [[f'{name}.html{anchor}', pages[name].short, heading, ' '.join(words)]
            for name in ORDER for anchor, heading, words in pages[name].sections]
    lines = ',\n'.join(json.dumps(row, ensure_ascii=False) for row in rows)
    return f'// Made by build.py.\nwindow.MUC_TIM = [\n{lines}\n];\n'


def check(pages, names):
    used = set()
    for page in pages.values():
        source = read(SOURCE / f'{page.name}.md')
        for found in UNWANTED.finditer(source):
            fault(page.name, f'"{found[0]}" is a word the guide does not use')
        for name in dict.fromkeys(page.screen_names):
            if not names.has(name):
                fault(page.name, f'nothing in the app is called "{name}"')
        for link in page.links:
            check_link(pages, page.name, link, page.name)
        used.update(page.pictures)
    for topic, target in TOPICS.items():
        check_link(pages, f'topic {topic}', target, 'index')
    for path in PICTURES.glob('*'):
        if path.name not in used:
            fault('anh', f'no page shows {path.name}')
    for path in SOURCE.glob('*.md'):
        if path.stem not in ORDER:
            fault('nguon', f'{path.name} is not in GROUPS')


def check_link(pages, where, link, here):
    page, _, anchor = link.partition('#')
    target = pages.get(page.removesuffix('.html')) if page else pages[here]
    if target is None or (page and not page.endswith('.html')):
        fault(where, f'{link} leads to no page')
    elif anchor and anchor not in target.anchors:
        fault(where, f'{link} leads to no heading')


def fetch_pictures():
    """Takes every picture again from where nguon/anh.json says: "branch:file.png" or "branch:file.pdf#page@dpi"."""
    PICTURES.mkdir(exist_ok=True)
    for name, place in json.loads(read(SOURCE / 'anh.json')).items():
        place, _, part = place.partition('#')
        show = ['git', 'show', f'origin/{place}']
        data = subprocess.run(show, cwd=REPOSITORY, check=True, capture_output=True).stdout
        if part:
            page, _, dpi = part.partition('@')
            with tempfile.TemporaryDirectory() as folder:
                paper = Path(folder) / 'in.pdf'
                paper.write_bytes(data)
                subprocess.run(['pdftoppm', '-png', '-singlefile', '-f', page, '-r', dpi or '80', paper,
                                Path(folder) / 'ra'], check=True)
                data = (Path(folder) / 'ra.png').read_bytes()
        (PICTURES / name).write_bytes(data)
        print(f'{name}: {len(data) // 1024} KB')


def main():
    parser = argparse.ArgumentParser(description='Builds the Vietnamese guide.')
    parser.add_argument('--kiem', action='store_true', help='only check that the pages are right and up to date')
    parser.add_argument('--anh', action='store_true', help='take the pictures again first')
    options = parser.parse_args()
    if options.anh:
        fetch_pictures()
    pages = {name: Page(name) for name in ORDER}
    made = {f'{name}.html': render(pages, page) for name, page in pages.items()}
    made['tim-kiem.js'] = search_index(pages)
    made['topics.json'] = json.dumps({'topics': TOPICS}, ensure_ascii=False, indent=2) + '\n'
    check(pages, Names())
    for name, text in made.items():
        path = HERE / name
        if options.kiem:
            if not path.exists() or read(path) != text:
                fault(name, 'is out of date: run python help/vi/build.py')
        else:
            path.write_text(text, encoding='utf-8', newline='\n')
    for path in HERE.glob('*.html'):
        if path.name not in made:
            fault(path.name, 'has no source; delete it')
    if faults:
        print('\n'.join(faults), file=sys.stderr)
        raise SystemExit(1)
    names = sum(len(page.screen_names) for page in pages.values())
    print(f'{len(pages)} pages, {names} names on screen checked, {len(TOPICS)} topics.')


if __name__ == '__main__':
    # A Windows console may not know Vietnamese letters.
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(encoding='utf-8', errors='replace')
    main()
