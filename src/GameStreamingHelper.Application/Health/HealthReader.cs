using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Monitoring;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Health;

/// <summary>
/// Reads the PC for <see cref="HealthRule"/> (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5). One thing that cannot be read
/// does not keep the others from being told. Not on the thread of the screen: it reads files, the registry and the Task Scheduler.
/// </summary>
/// <param name="programs">The programs on the PC.</param>
/// <param name="system">Screens, cards and what is running.</param>
/// <param name="probe">The rest of the PC.</param>
/// <param name="settings">The settings of the app; null when they could not be read.</param>
/// <param name="sunshine">Looks at the configuration of Sunshine again and says where it stands.</param>
/// <param name="isTriggerGone">Whether a Trigger that Sunshine runs is not on the PC.</param>
/// <param name="log">The log.</param>
public sealed class HealthReader(
    IInstalledComponents programs,
    ISystemFactsReader system,
    IHealthProbe probe,
    Func<AppSettings?> settings,
    Func<SunshineSetupState?> sunshine,
    Func<bool> isTriggerGone,
    IDiagnosticLog log)
{
    private static readonly string[] _sunshineProcess = [SunshineSetupContract.Program];

    public async Task<IReadOnlyList<HealthItem>> ReadAsync(CancellationToken cancellationToken)
    {
        var current = settings();
        string? place = Try("the place of the log", probe.FindSunshineLog);
        return HealthRule.Evaluate(new HealthFacts
        {
            Sunshine = Try("Sunshine", () => programs.Find(ComponentId.Sunshine)),
            ViGEmBus = Try("ViGEmBus", () => programs.Find(ComponentId.ViGEmBus)),
            Playnite = Try("Playnite", () => programs.Find(ComponentId.Playnite)),
            Rtss = Try("RTSS", () => programs.Find(ComponentId.Rtss)),
            IsSunshineRunning = Try("the processes", IsSunshineRunning),
            SunshineSetup = Try("the settings of Sunshine", sunshine),
            IsTriggerGone = Try("the Trigger", isTriggerGone),
            Log = Try("the log of Sunshine", () => LookAtLog(current?.SunshineLogPath, place)),
            Encoder = Try("the encoder", () => place is null ? null : SunshineEncoderRule.EncoderOf(probe.SampleLog(place))),
            HasOldViGEmBusUpdater = Try("the updater of ViGEmBus", probe.HasOldViGEmBusUpdater),
            PlayniteNow = Try("the settings of Playnite", () => probe.Playnite(current?.Playnite.Folder)),
            Extension = Try("the extension", () => (Playnite.PlayniteExtensionState?)probe.Extension(current?.Playnite.Folder)),
            UsesFpsLimit = current?.Profiles.Any(profile => profile.Display.FpsLimit.Mode != ProfileValueMode.Leave) ?? false,
            RtssNow = Try("RTSS now", probe.Rtss),
            Administrator = await AdministratorAsync(cancellationToken).ConfigureAwait(false),
            Gpus = Try("the cards", system.Gpus),
            Monitors = Try("the screens", system.Monitors),
            WindowsBuild = Try("Windows", () => (int?)probe.WindowsBuild()),
        });
    }

    /// <param name="set">The path the app was given.</param>
    /// <param name="found">Where Sunshine writes one now.</param>
    private SunshineLogFacts LookAtLog(string? set, string? found)
    {
        bool isSet = !string.IsNullOrWhiteSpace(set);
        bool isThere = isSet && probe.FileExists(set!);
        return new SunshineLogFacts(
            isSet,
            isThere,
            CanFind: found is not null && probe.FileExists(found),
            isThere ? SunshineLogLevelCheck.Evaluate(probe.SampleLog(set!)) : LogLevelVerdict.Unknown);
    }

    private bool? IsSunshineRunning() =>
        system.Processes(_sunshineProcess)?.Any(process => process.Name.Equals(SunshineSetupContract.Program, StringComparison.OrdinalIgnoreCase));

    private async Task<CloseGame.ElevatedCloseSetupState?> AdministratorAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await probe.AdministratorAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            SayNotRead("the permission to close games", ex);
            return null;
        }
    }

    /// <summary>Any kind of failure: the PC of the person can be in any state, and the line then says that it could not be read.</summary>
    private T? Try<T>(string what, Func<T?> read)
    {
        try
        {
            return read();
        }
        catch (Exception ex)
        {
            SayNotRead(what, ex);
            return default;
        }
    }

    // No message: it can carry a folder of the person (P11).
    private void SayNotRead(string what, Exception ex) =>
        log.Write(DiagnosticLevel.Warning, "health", DiagnosticEvents.HealthNotRead, what + " could not be read: " + ex.GetType().Name);
}
