using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Infrastructure.Launcher;
using GameStreamingHelper.Infrastructure.Startup;
using GameStreamingHelper.Infrastructure.Updates;

namespace GameStreamingHelper.App.Services;

/// <summary>A new version of the app (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3).</summary>
internal sealed partial class AppHost
{
    private Task? _updateWatchTask;

    /// <summary>Null in the copy of the zip, which does not update itself.</summary>
    internal AppUpdateService? Updates { get; private set; }

    internal AppUpdateWatch? UpdateWatch { get; private set; }

    /// <summary>Canceled when the app closes.</summary>
    internal CancellationToken Stopping => _stopping.Token;

    /// <param name="testReleases">Only for the proof of the CI: where the versions come from.</param>
    internal void PrepareUpdates(Uri? testReleases)
    {
        if (InstalledCopy.IsThisOne)
        {
            UseUpdater(new VelopackUpdater(testReleases), () => IsStreamOn(_store));
        }
    }

    internal void UseUpdater(IAppUpdater updater, Func<bool> streamOn)
    {
        Updates = new AppUpdateService(updater, streamOn, TimeProvider.System, _diagnosticLog);
        UpdateWatch = new AppUpdateWatch(Updates, new FeatureFlags(Settings), streamOn, TimeProvider.System, _diagnosticLog);
    }

    /// <summary>Started by the app once someone is listening to <see cref="AppUpdateWatch.Waiting"/>.</summary>
    internal void StartUpdateWatch()
    {
        if (UpdateWatch is { } watch)
        {
            var token = _stopping.Token;
            _updateWatchTask = SafeFire.RunLoopAsync(() => watch.RunAsync(token), _diagnosticLog, "app", "look for a new version");
        }
    }

    /// <summary>A stream, or something of one: a session to undo, or the gate running, which holds the stream while it lives.</summary>
    private static bool IsStreamOn(ISessionSnapshotStore store) => store.Exists() || new WindowsEndSessionPlaynite().GateRunning();
}
