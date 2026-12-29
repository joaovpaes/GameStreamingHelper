using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Infrastructure.Launcher;
using GameStreamingHelper.Infrastructure.Startup;
using GameStreamingHelper.Infrastructure.Updates;

namespace GameStreamingHelper.App.Services;

/// <summary>A new version of the app (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3).</summary>
internal sealed partial class AppHost
{
    /// <summary>Null in the copy of the zip, which does not update itself.</summary>
    internal AppUpdateService? Updates { get; private set; }

    /// <param name="testReleases">Only for the proof of the CI: where the versions come from.</param>
    internal void PrepareUpdates(Uri? testReleases)
    {
        if (InstalledCopy.IsThisOne)
        {
            Updates = new AppUpdateService(new VelopackUpdater(testReleases), () => IsStreamOn(_store), TimeProvider.System, _diagnosticLog);
        }
    }

    /// <summary>A stream, or something of one: a session to undo, or the gate running, which holds the stream while it lives.</summary>
    private static bool IsStreamOn(ISessionSnapshotStore store) => store.Exists() || new WindowsEndSessionPlaynite().GateRunning();
}
