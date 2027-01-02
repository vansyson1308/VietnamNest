# Desktop help

User guides live in [`help/`](../help/README.md): Markdown pages plus annotated
screenshots, built with MkDocs into offline HTML. They were merged from the archived
`ajisaacs/opennest-help` repository with its history.

## In the app

- **Help > OpenNest Help** opens the home topic; **Help > Your First Nest** opens the
  tutorial. Help has no hotkey: F1 belongs to the Clone tool, where it sets the part in
  place.
- Support Bed links its topic in place of inline explanation, through
  `HelpTopics.Show(this, HelpTopics.SupportGrid)`.
- `HelpForm` is a single WebView2 window on its own STA thread, so modal dialogs never
  disable it. It serves the help folder from the private virtual host
  `https://help.vietnamnest.local/`; off-site links open in the default browser. WebView2
  data goes to `%LOCALAPPDATA%\VietnamNest\WebView2`. On a PC without the WebView2 Runtime the page's file
  opens in the default browser instead.
- The help folder is `Help\` beside `VietnamNest.exe`. Set `OPENNEST_HELP_DIR` to a
  `help\site\` build to show other pages. Without either, the menu explains that help is
  not installed.
- A Windows `dotnet build` of `OpenNest.csproj` runs `python help/tools/build.py` when the
  pages, shots or markup change (`pip install -r help/requirements.txt` once) and copies
  `help\site\` to the build output's `Help\`. A failed help build only warns. CI
  (`CI=true`) skips it; pass `-p:InstallHelp=false` to skip it. It never reaches
  `dotnet publish` output.

## Topic IDs

`HelpTopics` constants are IDs, not file names. `help/docs/topics.json` maps each ID to a
page or `page.html#anchor`, and the help build fails if a mapped page is missing. An
unknown ID falls back to the home page. Add the ID to `topics.json` with any new
constant (`HelpTopicsTests` fails on an unmapped one), and never rename an existing ID.

## Packaging

The pages in `help/docs` describe OpenNest in English, so the installer does not ship them.
`Publish-Windows.ps1` copies `help/vi` into the package's `Help\` folder once it holds a built
site, or the folder given as `-HelpDirectory`. The Help workflow builds the English site on every
change under `help/`, so a broken link or unmapped topic fails there.

When a UI change alters a documented screen or workflow, update or recapture the
affected pages in `help/` in the same change (its README covers capture and markup).
