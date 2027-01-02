using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using OpenNest.Desktop;
using OpenNest.Forms;
using OpenNest.Product;
using OpenNest.Properties;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace OpenNest
{
    /// <summary>
    /// Periodically checks a Velopack release feed for updates and downloads
    /// them in the background. Never restarts the app on its own -- an open,
    /// unsaved nest must not be discarded out from under the user -- so
    /// callers must observe <see cref="UpdateReady"/> and call
    /// <see cref="ApplyAndRestart"/> once the user agrees to restart.
    /// </summary>
    /// <remarks>
    /// Updates are off, and nothing is asked of any address, until <see cref="ProductInfo.UpdateFeedUrl"/>
    /// names this edition's feed. Then a URL in <see cref="Settings.UpdateFeedUrl"/> points this
    /// Windows user's copies at another feed, and in Database mode the nest server's mirror
    /// (<c>{server}/updates/stable</c> or <c>/dev</c>) is read first, so a shop's workstations
    /// share one check and one download; the edition's own feed answers when the server has none.
    /// On the once-a-day and once-a-week development channels the background check waits until
    /// <see cref="DevBuildSchedule.BackgroundCheckDue"/>; <see cref="CheckNowAsync"/> never waits.
    /// </remarks>
    public sealed class UpdaterService : IDisposable
    {
        // Short first delay: most sessions are far shorter than the interval and
        // would otherwise never check; the delay keeps the check off startup.
        private static readonly TimeSpan FirstCheckDelay = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);

        private readonly UpdateManager _manager;
        private readonly SemaphoreSlim _checkLock = new(1, 1);
        private Timer _timer;
        // Read on the UI thread, written by background checks.
        private volatile VelopackAsset _pendingUpdate;
        private readonly UpdateChannel _channel = UpdateChannel.DevEveryBuild;
        private readonly bool _recordsRunningVersion;
        private DateTimeOffset? _runningSince;

        /// <summary>The outcome of <see cref="CheckNowAsync"/>.</summary>
        public enum CheckResult
        {
            /// <summary>Not a Velopack installation, so this copy cannot update itself.</summary>
            NotInstalled,
            UpToDate,
            /// <summary>A newer version is downloaded (now or earlier) and waits for <see cref="ApplyAndRestart"/>.</summary>
            UpdateReady,
            Failed,
        }

        /// <summary>
        /// Raised on the thread pool once an update has finished downloading, and again each
        /// time a newer one replaces it.
        /// </summary>
        public event Action<string> UpdateReady;

        public UpdaterService()
            : this(Settings.Default.UpdateFeedUrl, Settings.Default.UpdateIncludeDevBuilds,
                NestStorage.Settings.IsDatabaseMode ? NestStorage.Settings.ServerUrl : null)
        {
            _channel = UpdateChannelOption.Read(
                Settings.Default.UpdateIncludeDevBuilds, Settings.Default.UpdateDevBuildInterval);
            _recordsRunningVersion = true;
        }

        public UpdaterService(string feedUrl, bool includeDevBuilds, string serverUrl = null)
        {
            // Only a process started through VelopackApp (MainApp) has a locator;
            // test hosts and other embedders get no update checks.
            if (!VelopackLocator.IsCurrentSet)
                return;

            var source = CreateSource(ProductInfo.UpdateFeedUrl, feedUrl, includeDevBuilds, serverUrl);
            if (source != null)
                _manager = new UpdateManager(source);
        }

        /// <summary>True when this edition publishes updates; otherwise the app shows no update command.</summary>
        public static bool IsOffered => !string.IsNullOrWhiteSpace(ProductInfo.UpdateFeedUrl);

        /// <summary>
        /// Null, and so no check at all, while the edition publishes no feed. Otherwise a hand-set
        /// feed URL wins; then a nest server (Database mode) with the edition's feed as its fallback;
        /// then the edition's feed alone.
        /// </summary>
        internal static IUpdateSource CreateSource(string productFeedUrl, string feedUrl, bool includeDevBuilds,
            string serverUrl)
        {
            if (string.IsNullOrWhiteSpace(productFeedUrl))
                return null;
            if (!string.IsNullOrWhiteSpace(feedUrl))
                return new SimpleWebSource(feedUrl);

            var published = new SimpleWebSource(productFeedUrl);
            if (string.IsNullOrWhiteSpace(serverUrl))
                return published;

            var channel = includeDevBuilds ? "dev" : "stable";
            return new ServerFirstUpdateSource(new SimpleWebSource($"{serverUrl.TrimEnd('/')}/updates/{channel}"),
                published);
        }

        /// <summary>True once a downloaded update is waiting for <see cref="ApplyAndRestart"/>.</summary>
        public bool HasPendingUpdate => _pendingUpdate != null;

        /// <summary>True when this copy can update itself (a Velopack installation).</summary>
        public bool CanUpdate => _manager != null && _manager.IsInstalled;

        /// <summary>The version of the downloaded update, or null when none is pending.</summary>
        public string PendingVersion => _pendingUpdate?.Version.ToString();

        /// <summary>
        /// The running version: Velopack's package version when installed, otherwise
        /// the assembly's informational version without build metadata.
        /// </summary>
        public string CurrentVersion
        {
            get
            {
                if (CanUpdate && _manager.CurrentVersion != null)
                    return _manager.CurrentVersion.ToString();

                return DisplayVersion();
            }
        }

        /// <summary>The assembly's informational version without the "+commit" build metadata.</summary>
        public static string DisplayVersion() => Forms.MainStatusText.DisplayVersion(typeof(UpdaterService).Assembly);

        public void Start()
        {
            if (_manager is null || !_manager.IsInstalled)
                return;

            if (_recordsRunningVersion)
                RecordRunningVersion();

            _timer = new Timer(_ => _ = TickAsync(), null, FirstCheckDelay, CheckInterval);
        }

        /// <summary>
        /// Starts the once-a-day/once-a-week clock the first time this copy runs a version,
        /// however that version arrived (background update, Check for Updates, an installer).
        /// </summary>
        private void RecordRunningVersion()
        {
            try
            {
                var storedVersion = Settings.Default.UpdateRunningVersion;
                var storedSince = DevBuildSchedule.ParseSince(Settings.Default.UpdateRunningSince);
                var (version, since) = DevBuildSchedule.Observe(
                    storedVersion, storedSince, CurrentVersion, DateTimeOffset.Now);
                _runningSince = since;
                if (version == storedVersion && since == storedSince)
                    return;

                Settings.Default.UpdateRunningVersion = version;
                Settings.Default.UpdateRunningSince = DevBuildSchedule.FormatSince(since);
                Settings.Default.Save();
            }
            catch
            {
                // An unwritable settings file must not stop updates; the clock restarts next run.
            }
        }

        /// <summary>Applies the downloaded update and restarts the process. Call only after the user agrees.</summary>
        public void ApplyAndRestart()
        {
            var pending = _pendingUpdate;
            if (_manager != null && pending != null)
                _manager.ApplyUpdatesAndRestart(pending);
        }

        /// <summary>
        /// Checks the update source now and downloads a newer version if there is one (newer
        /// than a download already pending, too), raising <see cref="UpdateReady"/> as a
        /// background check would. Waits for a background check already in progress instead
        /// of running a second one.
        /// </summary>
        public async Task<CheckResult> CheckNowAsync()
        {
            if (!CanUpdate)
                return CheckResult.NotInstalled;

            try
            {
                return await CheckAndDownloadAsync() ? CheckResult.UpdateReady : CheckResult.UpToDate;
            }
            catch
            {
                return CheckResult.Failed;
            }
        }

        public void Dispose() => _timer?.Dispose();

        private async Task TickAsync()
        {
            if (!DevBuildSchedule.BackgroundCheckDue(_channel, _runningSince, DateTimeOffset.Now))
                return;

            try
            {
                await CheckAndDownloadAsync();
            }
            catch
            {
                // Network hiccup or feed unreachable -- retry next tick.
            }
        }

        /// <summary>
        /// Checks the feed even when an update is already downloaded: a copy left open overnight
        /// must not restart into the evening's build when newer ones followed it.
        /// </summary>
        /// <returns>True when an update is downloaded and pending.</returns>
        private async Task<bool> CheckAndDownloadAsync()
        {
            VelopackAsset downloaded;
            await _checkLock.WaitAsync();
            try
            {
                try
                {
                    var update = await _manager.CheckForUpdatesAsync();
                    var target = update?.TargetFullRelease;
                    if (!IsNewerThanPending(target?.Version, _pendingUpdate?.Version))
                        return _pendingUpdate != null;

                    try
                    {
                        await _manager.DownloadUpdatesAsync(update);
                    }
                    catch
                    {
                        // Velopack may clear older packages even when a download fails, so the
                        // pending update is whatever complete package is still on disk.
                        _pendingUpdate = LocalPendingUpdate();
                        throw;
                    }

                    _pendingUpdate = target;
                    downloaded = target;
                }
                catch when (_pendingUpdate != null)
                {
                    // Feed unreachable or a newer download failed: the earlier download still applies.
                    return true;
                }
            }
            finally
            {
                _checkLock.Release();
            }

            UpdateReady?.Invoke(downloaded.Version.ToString());
            return true;
        }

        /// <summary>True when the feed's newest version should replace the pending download.</summary>
        internal static bool IsNewerThanPending(SemanticVersion available, SemanticVersion pending) =>
            available != null && (pending == null || available > pending);

        private VelopackAsset LocalPendingUpdate()
        {
            try
            {
                return _manager.UpdatePendingRestart;
            }
            catch
            {
                return null;
            }
        }
    }
}
