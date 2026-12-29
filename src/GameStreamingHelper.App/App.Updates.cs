using GameStreamingHelper.Application.Updates;

namespace GameStreamingHelper.App;

/// <summary>What the person hears about the versions of the app (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3).</summary>
public partial class App
{
    /// <summary>Nothing in the copy of the zip, which does not update itself.</summary>
    private void WireUpdates(IReadOnlyList<string> args)
    {
        if (_host is not { Updates: { } updates, UpdateWatch: { } watch } host)
        {
            return;
        }

        watch.Waiting += update => Post("tray", "tell about the new version", () => TellVersion(update.Downloaded ? "Update.Ready" : "Update.Found", update.Version));
        if (UpdateArguments.ParseUpdatedFrom(args) is { } previousVersion)
        {
            // Posted: whatever goes wrong here must not keep the app from opening.
            Post("tray", "tell how the update went", () =>
            {
                bool updated = updates.ReopenedFrom(previousVersion);
                TellVersion(updated ? "Update.Done" : "Update.NotInstalled", updates.CurrentVersion, warning: !updated);
            });
        }

        host.StartUpdateWatch();
    }

    private void TellVersion(string textKey, string version, bool warning = false) =>
        _tray?.ShowVersion(textKey + ".Title", textKey + ".Text", version, warning, ShowGeneral);

    private void ShowGeneral()
    {
        ShowMainWindow();
        _window?.ShowGeneral();
    }

    /// <summary>The proof of the CI (<c>--update-test</c>): the three clicks of the person, one after the other. The app that the updater
    /// opens is a common one, and its log says how it went.</summary>
    private async Task RunUpdateTestAsync()
    {
        if (_host?.Updates is not { } updates)
        {
            return;
        }

        await updates.LookAsync(CancellationToken.None);
        await updates.DownloadAsync(CancellationToken.None);
        if (updates.Install())
        {
            ExitApp();
        }
    }
}
