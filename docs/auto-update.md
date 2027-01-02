# Desktop updates

The app can update itself through [Velopack](https://velopack.io). In this edition **updates are off**: until
`ProductInfo.UpdateFeedUrl` names a feed, `UpdaterService.CreateSource` returns null, no update manager
exists, no address is ever asked, and neither **Help > Check for Updates...** nor the Updates page in Options
shows. `scripts/Test-Installer.ps1` watches an installed copy past the first check time and fails on any
connection.

## Turning them on

1. Host the `installer/` folder that `scripts/Publish-Windows.ps1` writes: `releases.win.json` and the
   `-full.nupkg` must sit side by side under one https address. Any static file server works, and so does a
   public GitHub repository's latest release (`https://github.com/<owner>/<name>/releases/latest/download`).
2. Set `ProductInfo.UpdateFeedUrl` to that address and `ProductInfo.DownloadPageUrl` to the page with the
   installer, then release. Copies sold before this cannot learn the address; they need one manual install.
3. For each later version, raise `<Version>` in `src/OpenNest/OpenNest.csproj` and replace the feed's files.

## What an updating copy does

`UpdaterService` asks the feed one minute after startup and every 30 minutes after that, and downloads a newer
version in the background. A green arrow beside the status bar's version offers to restart into it; nothing
restarts without that. A download nobody restarts for is applied at the next start (`VelopackApp.Build().Run()`
in `MainApp`). Nothing runs while the app is closed. Only installed copies update (`UpdateManager.IsInstalled`);
build output never does.

In Database mode the nest server's mirror (`{server}/updates/stable` or `/dev`) is read first and the edition's
feed is its fallback (`ServerFirstUpdateSource`). The server mirrors nothing until `OPENNEST_UPDATES` names a
GitHub repository; see [the mirror](nest-storage.md#update-feed-mirror). A feed URL set by hand in Options wins
over both. The development-build choices in Options only pick the mirror's channel.

Settings live in `%APPDATA%\VietnamNest\user-settings.json` (`AppDataSettingsProvider`), never in
`%LOCALAPPDATA%\VietnamNest`: that is the Velopack install folder, which setup clears on a reinstall.
