using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Health;

/// <summary>
/// Does what the button of a line of the Health screen says (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5), each by the
/// piece that already did it elsewhere. What only leads somewhere (a page, the "Sunshine settings" card) is up to the screen.
/// </summary>
/// <param name="probe">Where Sunshine writes its log.</param>
/// <param name="actions">Windows, RTSS and Playnite.</param>
/// <param name="components">Installs the programs.</param>
/// <param name="extension">Installs the extension of Playnite.</param>
/// <param name="appData">Where the data folder of Playnite is looked for when none was given.</param>
/// <param name="settings">The settings of the app.</param>
/// <param name="save">Saves a change of them.</param>
public sealed class HealthFixes(
    IHealthProbe probe,
    IHealthActions actions,
    ComponentService components,
    PlayniteExtensionService extension,
    string appData,
    Func<AppSettings> settings,
    Func<Func<AppSettings, AppSettings>, CancellationToken, Task> save)
{
    public Task<HealthAnswer> RunAsync(HealthItem item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Fix switch
        {
            HealthFix.InstallProgram => InstallProgramAsync(item, cancellationToken),
            HealthFix.UseSunshineLog => UseSunshineLogAsync(cancellationToken),
            // The setting of the controller is only in the full screen, and the first setup only outside it.
            HealthFix.OpenPlaynite => Task.FromResult(actions.OpenPlaynite(fullScreen: item.Finding == HealthFinding.PlayniteIgnoresController)),
            HealthFix.InstallExtension => InstallExtensionAsync(cancellationToken),
            HealthFix.StartRtss => actions.StartRtssAsync(cancellationToken),
            HealthFix.AllowRtss => actions.AllowRtssAsync(cancellationToken),
            HealthFix.AllowAdministrator => actions.AllowAdministratorAsync(cancellationToken),
            _ => Task.FromResult(HealthAnswer.None),
        };
    }

    /// <summary>How it went is told by the program itself: it has its own words for a download and for each problem.</summary>
    private async Task<HealthAnswer> InstallProgramAsync(HealthItem item, CancellationToken cancellationToken)
    {
        if (item.Program is { } program)
        {
            components.Look();
            await components.InstallAsync([program], cancellationToken).ConfigureAwait(false);
        }

        return HealthAnswer.None;
    }

    private async Task<HealthAnswer> UseSunshineLogAsync(CancellationToken cancellationToken)
    {
        if (LogPathRule.Check(probe.FindSunshineLog()) is not { IsValid: true, Path: { } path } || !probe.FileExists(path))
        {
            return HealthAnswer.Failed;
        }

        await save(now => now with { SunshineLogPath = path }, cancellationToken).ConfigureAwait(false);
        return HealthAnswer.None;
    }

    private async Task<HealthAnswer> InstallExtensionAsync(CancellationToken cancellationToken)
    {
        string? folder = settings().Playnite.Folder ?? extension.SuggestFolder(appData);
        var result = extension.Install(folder);
        if (folder is null && components.All.Any(program => program is { Id: ComponentId.Playnite, Standing: not ComponentStanding.Missing }))
        {
            // Just installed, or never opened: it has no data folder yet.
            (result, folder) = extension.InstallBeforeFirstRun(appData);
        }

        if (result.Outcome != PlayniteExtensionOutcome.Done)
        {
            return result.PlayniteOpen ? HealthAnswer.PlayniteOpen : HealthAnswer.Failed;
        }

        // The folder is remembered only once the extension is in it.
        await save(now => now with { Playnite = now.Playnite with { Folder = folder } }, cancellationToken).ConfigureAwait(false);
        return HealthAnswer.None;
    }
}
