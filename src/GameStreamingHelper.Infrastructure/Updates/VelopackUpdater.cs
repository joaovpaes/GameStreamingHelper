using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Domain;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace GameStreamingHelper.Infrastructure.Updates;

/// <summary>The updates of the installed copy, by Velopack. Never made for the copy of the zip: Velopack would write files of its own
/// (P11).</summary>
/// <param name="releases">The page the versions come from; only the proof of the CI gives another one.</param>
/// <param name="downloader">Who talks to the internet; only the tests give another one.</param>
/// <param name="locator">Where the installed version is; only the tests give another one.</param>
public sealed class VelopackUpdater(Uri? releases = null, IFileDownloader? downloader = null, IVelopackLocator? locator = null) : IAppUpdater
{
    /// <summary>Whatever channel the installed version came from, a preview included (T8).</summary>
    private const string Channel = "stable";

    // Made when first needed: most of the time nobody asks for an update.
    private readonly Lazy<UpdateManager> _manager = new(() => new UpdateManager(
        new StableReleaseSource(downloader ?? new HttpClientFileDownloader(), releases ?? OfficialReleases),
        new UpdateOptions { ExplicitChannel = Channel, AllowVersionDowngrade = false },
        locator));

    private UpdateInfo? _found;

    public static Uri OfficialReleases { get; } = new(ProductName.RepositoryUrl + "/releases/");

    public string CurrentVersion => _manager.Value.CurrentVersion?.ToString() ?? string.Empty;

    public async Task<AppUpdate?> LookAsync(CancellationToken cancellationToken)
    {
        // Velopack takes no token here. The request ends by itself in a minute, so whoever stops does not wait for it.
        _found = await _manager.Value.CheckForUpdatesAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        if (_found is null)
        {
            return null;
        }

        var target = _found.TargetFullRelease;
        long bytes = _found.DeltasToTarget.Length > 0 ? _found.DeltasToTarget.Sum(delta => delta.Size) : target.Size;
        bool downloaded = _manager.Value.UpdatePendingRestart is { } waiting && waiting.Version == target.Version;
        return new AppUpdate(target.Version.ToString(), bytes, downloaded);
    }

    public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) =>
        _manager.Value.DownloadUpdatesAsync(
            _found ?? throw new InvalidOperationException("nothing was found to download"), progress, cancellationToken);

    // Silent: a window of the updater would speak another language than the app. The app that opens again says how it went.
    public void InstallOnceClosed(IReadOnlyList<string> restartArguments) =>
        _manager.Value.WaitExitThenApplyUpdates(
            _found?.TargetFullRelease ?? throw new InvalidOperationException("nothing was found to install"),
            silent: true,
            restart: true,
            [.. restartArguments]);
}
