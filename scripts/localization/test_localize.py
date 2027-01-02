"""Run: python scripts/localization/test_localize.py"""

import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import csharp_strings as cs  # noqa: E402
import localize  # noqa: E402

TR = localize.TR


def catalog(texts, by_file=None):
    with tempfile.TemporaryDirectory() as folder:
        Path(folder, "a.json").write_text(json.dumps({"texts": texts, "in": by_file or {}}), "utf-8")
        return localize.Catalog(Path(folder))


def rewrite(source, texts, by_file=None, name="A.cs"):
    return localize.rewrite(source, catalog(texts, by_file), name)[0]


class RewriteTests(unittest.TestCase):
    def test_literal(self):
        self.assertEqual(rewrite('x.Text = "Save";', {"Save": "Lưu"}), f'x.Text = {TR}.S("Save");')

    def test_untranslated_source_is_unchanged(self):
        source = 'x = $"a {b("c")}" + @"d\\e" + """f"""; // "g"'
        self.assertEqual(rewrite(source, {"other": "khác"}), source)

    def test_interpolation_keeps_formats_and_escapes(self):
        self.assertEqual(rewrite('y = $"Cut {a + b:0.00} of {n,3} {{x}}";', {"Cut {0:0.00} of {1,3} {{x}}": "v"}),
                         f'y = {TR}.F("Cut {{0:0.00}} of {{1,3}} {{{{x}}}}", new object[] {{ a + b, n }});')

    def test_chain_folds_into_one_sentence_on_the_same_lines(self):
        source = 'y = "Plate " + n + " of "\n    + Count() + ".";\nz();'
        text = rewrite(source, {"Plate {0} of {1}.": "Tấm {0}/{1}."})
        self.assertEqual(text, f'y = {TR}.F("Plate {{0}} of {{1}}.", new object[] {{ n, Count() }})\n;\nz();')

    def test_spaces_around_a_text_are_not_part_of_its_key(self):
        self.assertEqual(rewrite('y = a + " copy ";', {"copy": "bản sao"}), f'y = a + {TR}.S(" copy ");')

    def test_texts_inside_holes(self):
        self.assertEqual(rewrite('y = $"id {(on ? "On" : "Off")}";', {"On": "Bật"}),
                         f'y = $"id {{(on ? ({TR}.S("On")) : "Off")}}";')
        self.assertEqual(rewrite('y = $"id {name ?? "Part"}";', {"Part": "Chi tiết"}),
                         f'y = $"id {{name ?? ({TR}.S("Part"))}}";')

    def test_places_that_are_not_shown(self):
        for source in ('if (a == "Save") b();', 'switch (a) { case "Save": break; }', 'x = a is "Save" or "Save";',
                       'x = map["Save"];', '[Name("Save")] class A { }', 'void A(string b = "Save") { }',
                       'button.Name = "Save";', 'x = a switch { "Save" => 1 };'):
            self.assertEqual(rewrite(source, {"Save": "Lưu"}), source)

    def test_compared_control_text_is_translated_with_the_control(self):
        self.assertIn(f'.Text == {TR}.S("Save")', rewrite('if (label.Text == "Save") b();', {"Save": "Lưu"}))

    def test_constant_becomes_a_property(self):
        self.assertEqual(rewrite('class A { private const string T = "Save"; }', {"Save": "Lưu"}),
                         f'class A {{ private static string T => {TR}.S("Save"); }}')
        self.assertEqual(rewrite('{ const string t = "Save"; }', {"Save": "Lưu"}), f'{{  string t = {TR}.S("Save"); }}')

    def test_format_provider_is_kept(self):
        self.assertEqual(rewrite('string.Create(Inv, $"Size {a}")', {"Size {0}": "Khổ {0}"}),
                         f'string.Create(Inv, $"{{({TR}.F(Inv, "Size {{0}}", new object[] {{ a }}))}}")')

    def test_a_file_can_word_a_text_its_own_way(self):
        source = 'x = "Left";'
        self.assertEqual(rewrite(source, {"Left": "Trái"}, {"A.cs": {"Left": "Còn"}}), f'x = {TR}.S("Left", "A.cs");')
        self.assertEqual(rewrite(source, {"Left": "Trái"}, {"A.cs": {"Left": None}}), source)

    def test_default_values_are_reported_because_they_stay_english(self):
        source = 'class A { void M(string title = "Save As") { } }'
        text = next(t for t in cs.walk(cs.SourceTexts(source).texts) if t.key == "Save As")
        self.assertEqual("default value", text.skip)
        self.assertFalse(localize.unshown(Path("OpenNest/A.cs"), text))

    def test_constant_an_attribute_uses_stays_constant(self):
        source = 'class A { private const string T = "Save"; [Name(T)] int b; }'
        self.assertEqual(rewrite(source, {"Save": "Lưu"}), source)

    def test_plural_endings_disappear(self):
        self.assertEqual(rewrite('y = $"{n} {word}{(n == 1 ? "" : "s")}";', {}),
                         f'y = $"{{n}} {{word}}{{(n == 1 ? "" : ({TR}.Plural("s")))}}";')
        self.assertEqual(rewrite('y = $"{n:0}s";', {}), 'y = $"{n:0}s";')

    def test_raw_and_verbatim_strings(self):
        token = cs.Lexer('"""\n    one\n      two\n    """').tokens()[0][0]
        self.assertEqual(token.parts, [("text", "one\n  two")])
        token = cs.Lexer('$@"a\\{b:x}""c"').tokens()[0][0]
        self.assertEqual([p[0] for p in token.parts], ["text", "hole", "text"])

    def test_placeholders_are_checked(self):
        self.assertFalse(list(localize.placeholder_problems("{0} part{1}", "{0} chi tiết")))
        self.assertTrue(list(localize.placeholder_problems("{0} part", "{1} chi tiết")))
        self.assertTrue(list(localize.placeholder_problems("{0} part", "{0 chi tiết")))

    def test_attributes_on_every_enum_member_stay(self):
        source = 'enum E { [D("Hello")] A, [D("Hello")] B } class C { object x = F(1, ["Hello"]); }'
        self.assertEqual(rewrite(source, {"Hello": "Chào"}).count("Tr.S"), 1)

    def test_plural_ending_wins_over_a_unit_of_the_same_letter(self):
        texts = {"A.cs": {"s": "gi"}}
        self.assertIn('Plural("s")', rewrite('y = n == 1 ? "" : "s";', {}, texts))
        self.assertIn('Tr.S("s", "A.cs")', rewrite('Box(pierce, "s");', {}, texts))

    def test_commands_in_sentences_carry_the_menu_names(self):
        labels = {"Nest": {"Bản xếp"}, "Edit": {"Sửa"}, "Edit Plate": {"Sửa tấm"}}
        good = {"Use Nest > Edit to unlock it.": "Chọn Bản xếp > Sửa để mở khóa."}
        self.assertFalse(list(localize.command_problems(good, labels)))
        renamed = {"Use Nest > Edit Plate to unlock it.": "Chọn Bản xếp > Chỉnh tấm để mở khóa."}
        self.assertEqual(len(list(localize.command_problems(renamed, labels))), 1)
        self.assertFalse(list(localize.command_problems({"a > b": "a > b"}, labels)))

    def test_menu_label_is_the_one_with_an_access_key(self):
        labels = localize.command_labels(catalog({"File": "File", "&File": "&Tệp", "Open...": "Mở..."}))
        self.assertEqual(labels, {"File": {"Tệp"}, "Open": {"Mở"}})


if __name__ == "__main__":
    unittest.main()
