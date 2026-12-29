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

        watch.Waiting += update => Post("tray", "tell about the new version", () => Tell(AppUpdateNotice.Waiting(update)));
        if (UpdateArguments.ParseUpdatedFrom(args) is { } previousVersion)
        {
            // Posted: whatever goes wrong here must not keep the app from opening.
            Post("tray", "tell how the update went", () => Tell(AppUpdateNotice.Reopened(updates.ReopenedFrom(previousVersion), updates.CurrentVersion)));
        }

        host.StartUpdateWatch();
    }

    /// <summary>What the person hears about the programs the app uses (E21d, docs/adr/0027-instalacao-completa-e-smart-wizard.md).</summary>
    private void WireComponents()
    {
        if (_host is { ComponentWatch: { } watch } host)
        {
            watch.Waiting += programs => Post("tray", "tell about the new programs", () => _tray?.ShowComponents(programs, ShowGeneral));
            host.StartComponentWatch();
        }
    }

    private void Tell(AppUpdateNotice notice) => _tray?.ShowUpdate(notice, ShowGeneral);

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
