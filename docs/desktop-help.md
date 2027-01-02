# Desktop help

Two guides live in `help/`:

- `help/vi`: the Vietnamese guide to VietnamNest. The app opens this one and the installer ships it.
- [`help/docs`](../help/README.md): OpenNest's English guide, built with MkDocs. It describes the nesting window in
  detail, and is neither shipped nor opened by the app. The Help workflow still builds it, so a broken link or
  unmapped topic fails there.

## The Vietnamese guide

Plain HTML that opens from a folder: no server, no network, and nothing to install to build it.

| File | What it is |
|---|---|
| `nguon/*.md` | The text, one file a page. Edit these |
| `nguon/anh.json` | Where each picture comes from: `artifact/file.png`, or `artifact/file.pdf#page@dpi` |
| `build.py` | Builds the pages, the search index and `topics.json`; standard library only |
| `*.html`, `tim-kiem.js`, `topics.json` | Built, and committed, so a build of the app needs no Python |
| `giao-dien.css`, `trang.js` | The look, for screen and paper, and the search |

```bash
python3 help/vi/build.py          # build the pages
python3 help/vi/build.py --kiem   # check only: what GuideTests runs
```

To take the pictures again after a screen changed, download the `shop-pages`, `papers` and `installer-shots`
artifacts of the workflows, each into a folder of its own name, then:

```bash
python3 help/vi/build.py --anh artifacts-folder
```

In the sources, `[[Xuất file]]` is the exact text of something on screen. It becomes `<b class="nut">`, and the build
fails when no text in the interface's source reads that way. So whoever renames a button hears which pages name it.
The build also fails on a dead link, a picture that is missing or unused, a topic without a page, pages that were not
built again after an edit, and words `vietnamese-terms.md` keeps out.

A picture is a block: `!! file.png | caption`, an optional `cat x y width height` to show part of it, then a line
`number x y` for every mark, in the picture's own pixels. The marks are drawn over the picture, never into it, so a
new screenshot keeps them. Look at the page again after taking pictures: a mark stays where it was while a button may
have moved. `GuideTests` leaves pictures of every page, as `guide-*.png`, beside the other pictures of the Shop pages
workflow.

## In the app

- **F1** and **Hướng dẫn** open the guide at the page on screen. `ShopHelp.TopicOf` maps the pages; a page or dialog
  with a closer topic overrides `HelpTopic`. A dialog without one uses the page it was opened from.
- In the nesting window the Help menu opens the home topic and the first nest. F1 belongs to the Clone tool there,
  where it sets the part in place.
- `HelpForm` is a single WebView2 window on its own STA thread, so modal dialogs never disable it. It serves the help
  folder from the private virtual host `https://help.vietnamnest.local/`; off-site links open in the default browser.
  WebView2 data goes to `%LOCALAPPDATA%\VietnamNest\WebView2`. On a PC without the WebView2 Runtime the page's file
  opens in the default browser instead.
- The help folder is `Help\` beside `VietnamNest.exe`. Set `OPENNEST_HELP_DIR` to another built folder to show that.
- A Windows build of `OpenNest.csproj` copies `help/vi` to the output's `Help\`; `-p:InstallHelp=false` leaves it out.
  `Publish-Windows.ps1` does the same for the installer, or takes the folder given as `-HelpDirectory`.

## Topic IDs

`ShopHelp` and `HelpTopics` constants are IDs, not file names. `TOPICS` in `help/vi/build.py` maps each to a page or
`page.html#anchor`; an unknown ID falls back to the home page. Add the ID there with any new constant (`GuideTests`
fails on an unmapped one), and never rename an existing ID. `help/docs/topics.json` does the same for the English guide.

When a change alters a screen or a step, update the page that describes it in the same change.
