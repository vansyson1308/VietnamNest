# Vietnamese texts

The source stays as upstream wrote it, in English. A build compiles a rewritten copy of it, in
which every text the catalog translates is looked up in `OpenNest.Localization`. Merging upstream
therefore never meets a translated line.

## How a text becomes Vietnamese

1. `Directory.Build.targets` runs `scripts/localization/localize.py rewrite` before each of the
   projects in `LocalizedProjects` compiles. It writes the changed files to `obj/.../vi/`, on the
   same line numbers, and compiles those instead.
2. `"Save"` becomes `Tr.S("Save")`. An interpolated or joined text becomes one sentence with
   places for its values: `$"Plate {n} of {count}"` is `Tr.F("Plate {0} of {1}", ...)`, so a
   translation can put them in another order.
3. `ProductLanguage` (`src/OpenNest/Product/`) picks the language when the app starts: Vietnamese,
   unless `%APPDATA%\OpenNest\language.txt` or `OPENNEST_LANGUAGE` says `en`. Until it does, every
   lookup gives back the English, which is what the tests, servers and command lines use.

The build needs Python 3. Without it the app builds in English with a warning; release builds pass
`-p:RequireLocalizedTexts=true` and fail instead.

Code written for this edition (`src/OpenNest/Product/`, `src/VietnamNest.Shop/`) holds its
Vietnamese texts directly and has no entries here.

## The catalog

`src/OpenNest.Localization/vi/*.json`, in the words of [vietnamese-terms.md](vietnamese-terms.md):

| Section | Holds |
|---|---|
| `texts` | English text to Vietnamese, without the spaces around it. One file per project. |
| `in` | Another wording for one file, or `null` where that file must keep the English. In `by-file.json`. |
| `in` → `values` | Names of choices the code stores and compares in English: enum members, lead types, engines. |
| `keep` | Texts that stay English: file keywords, names, log lines. |

- **A text that is stored, compared or sent must stay English where it is.** Show it through
  `Tr.Value(...)`, which reads `values`. Lists need no code: `TranslatedWindows` shows their items by
  name and the code still reads the English item. Enum values inside a translated sentence are
  named the same way.
- **A parameter's default value must be a constant**, so a text there would stay English. Default to
  `null` and write `name ?? "Text"` in the method; `check` refuses the other way.
- **An English plural ending** (`count == 1 ? "" : "s"`) disappears by itself.
- **A command named in a sentence** ("Nest > Edit") must carry the name its menu shows; `check`
  compares them.

## Windows

Vietnamese is longer than English. `src/OpenNest/Translated/` finishes each window just before it
is first seen: `TextRoom` widens what its text outgrew and moves the rest along, so the Designer
files stay as they are. `VietnameseScreenTests` opens the windows and fails on English left in
them and on texts that are cut:

```sh
OPENNEST_LANGUAGE=vi dotnet test tests/OpenNest.WinForms.Tests/OpenNest.WinForms.Tests.csproj --filter VietnameseScreenTests
```

With `OPENNEST_SCREENS` naming a folder, those tests and any others also leave a picture of each
window there and list what is wrong in `problems.txt`. The flows in `help/shots/flows/` run in
either language: `app_language.py` finds the Vietnamese label of each English one.

`VietnameseFileTests` (`tests/OpenNest.Tests`, run the same way) writes nests, drawings and machine
programs in both languages and compares them. Never translate a text that reaches such a file.

## Numbers

Lengths take a decimal point, as CAD programs and machine controls in Vietnam show them, and money
is written `1.234.567 đ`. `ProductLanguage.Culture` says why. Code that writes files names the
invariant culture itself.

Nests start in millimeters (`src/OpenNest/Translated/FirstStart.cs`). The nesting engines' steps are
lengths in inches, so the app solves a millimeter job through `MillimeterNesting`.

## Taking a new version from upstream

```sh
git fetch upstream && git merge upstream/master
python3 scripts/localization/localize.py check
python3 scripts/localization/localize.py todo > todo.json
```

`check` names texts that are new, texts the source no longer has, and broken placeholders. `todo.json`
lists the new ones with the places that use them. Translate them in the file of their project, move a
changed sentence's old entry to its new English, and delete what is gone. Then run `check`,
`test_localize.py` and the two Vietnamese test runs above.

Conflicts can only be in the few source lines that call `Tr` themselves, which
`git grep -n "Tr\.\(S\|F\|Value\)(" src` lists.
