using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Infrastructure.Components;
using GameStreamingHelper.Infrastructure.Playnite;

namespace GameStreamingHelper.App.Services;

/// <summary>Playnite, Sunshine, ViGEmBus and RTSS: where each one stands and how it gets on the PC
/// (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E21).</summary>
internal sealed partial class AppHost
{
    private Task? _componentWatchTask;
    private ComponentDownloads? _componentDownloads;

    /// <summary>Null until <see cref="PrepareComponents"/>: the UI tests never read or change the programs of the PC.</summary>
    internal ComponentService? Components { get; private set; }

    internal ComponentWatch? ComponentWatch { get; private set; }

    /// <summary>The installer of <see cref="Components"/> for the whole PC, which the assistant also uses to change Sunshine in the same prompt.</summary>
    private TogetherInstaller? _together;

    internal void PrepareComponents()
    {
        _componentDownloads = new ComponentDownloads();
        var administrator = new AdministratorInstaller();
        UseComponents(
            new WindowsInstalledComponents(() => Settings.Current.Playnite.Folder),
            _componentDownloads,
            new PlayniteInstaller(new FilePlayniteFiles().IsPlayniteOpen),
            administrator,
            administrator,
            () => IsStreamOn(_store));
    }

    internal void UseComponents(
        IInstalledComponents installed,
        IComponentDownloads downloads,
        IComponentInstaller forThePerson,
        IComponentInstaller forThePc,
        IPcSetup together,
        Func<bool> streamOn)
    {
        _together = new TogetherInstaller(forThePc, together);
        Components = new ComponentService(installed, downloads, forThePerson, _together, streamOn, TimeProvider.System, _diagnosticLog);
        ComponentWatch = new ComponentWatch(Components, new FeatureFlags(Settings), streamOn, TimeProvider.System, _diagnosticLog);
    }

    /// <summary>Started by the app once someone is listening to <see cref="ComponentWatch.Waiting"/>.</summary>
    internal void StartComponentWatch()
    {
        if (ComponentWatch is { } watch)
        {
            var token = _stopping.Token;
            _componentWatchTask = SafeFire.RunLoopAsync(() => watch.RunAsync(token), _diagnosticLog, "app", "look at the programs");
        }
    }

    private async Task StopComponentsAsync()
    {
        if (_componentWatchTask is not null)
        {
            await _componentWatchTask.ConfigureAwait(false);
        }

        _componentDownloads?.Dispose();
    }
}
