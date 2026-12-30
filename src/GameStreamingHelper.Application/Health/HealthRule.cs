using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Monitoring;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Health;

/// <summary>
/// Says, line by line, whether the PC is ready for a stream, and what the app can do about what is not
/// (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5). It only judges what it is given (P8), and what could not be read is
/// never a problem. What depends on something that is missing has no line: the missing thing says it all.
/// </summary>
public static class HealthRule
{
    /// <summary>Windows 11 26H2, the one the app is made and tested on (ADR 0051). Changes with the PC of the author.</summary>
    public const int TestedWindowsBuild = 26300;

    // Who makes the official Sunshine, as its installer tells Windows; the second one is where the project moved to.
    private static readonly string[] _sunshinePublishers = ["LizardByte", "SunshineStream"];

    // As Sunshine calls encoding with the processor.
    private const string SoftwareEncoder = "software";

    public static IReadOnlyList<HealthItem> Evaluate(HealthFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        bool hasSunshine = facts.Sunshine is not null || facts.IsSunshineRunning == true;
        HealthItem?[] items =
        [
            Sunshine(facts),
            hasSunshine ? Log(facts) : null,
            hasSunshine ? Settings(facts) : null,
            Controller(facts, hasSunshine),
            hasSunshine ? Apps(facts) : null,
            Playnite(facts),
            facts.Playnite is null ? null : Extension(facts),
            Rtss(facts),
            Administrator(facts),
            hasSunshine ? Video(facts) : null,
            Hdr(facts),
            Windows(facts),
        ];
        return [.. items.OfType<HealthItem>()];
    }

    private static HealthItem Sunshine(HealthFacts facts)
    {
        if (facts.Sunshine is not { } here)
        {
            return facts.IsSunshineRunning == true
                ? new(HealthSubject.Sunshine, HealthLevel.Unknown, HealthFinding.SunshineUnknown)
                : Missing(HealthSubject.Sunshine, HealthFinding.SunshineMissing, ComponentId.Sunshine);
        }

        var standing = StandingOf(here, ComponentId.Sunshine);
        if ((here.Publisher is { } publisher && !_sunshinePublishers.Contains(publisher, StringComparer.OrdinalIgnoreCase)) || standing == ComponentStanding.Unreadable)
        {
            return Attention(HealthSubject.Sunshine, HealthFinding.SunshineNotOfficial);
        }

        return facts.IsSunshineRunning == false ? Attention(HealthSubject.Sunshine, HealthFinding.SunshineClosed)
            : standing == ComponentStanding.Old
                ? new(HealthSubject.Sunshine, HealthLevel.Attention, HealthFinding.SunshineOld, HealthFix.InstallProgram, ComponentId.Sunshine, here.Version)
            : standing == ComponentStanding.ByHand ? new(HealthSubject.Sunshine, HealthLevel.Attention, HealthFinding.SunshineOldByHand, Detail: here.Version)
            : ComponentRule.IsNewer(here.Version, ApprovedComponents.Sunshine.Version)
                ? new(HealthSubject.Sunshine, HealthLevel.Info, HealthFinding.SunshineNewer, Detail: here.Version)
            : new(HealthSubject.Sunshine, HealthLevel.Ok, HealthFinding.SunshineReady, Detail: here.Version);
    }

    private static HealthItem Log(HealthFacts facts)
    {
        if (facts.Log is not { } log)
        {
            return Unknown(HealthSubject.SunshineLog, HealthFinding.LogUnknown);
        }

        if (!log.IsSet || !log.IsThere)
        {
            return Attention(
                HealthSubject.SunshineLog,
                log.IsSet ? HealthFinding.LogGone : HealthFinding.LogNotSet,
                log.CanFind ? HealthFix.UseSunshineLog : HealthFix.None);
        }

        // The setting itself says it best; the lines of the log, only when it could not be read.
        if (IsRead(facts.SunshineSetup) ? Has(facts, SunshineParts.Log) : log.Level == LogLevelVerdict.Insufficient)
        {
            return Attention(HealthSubject.SunshineLog, HealthFinding.LogShort, HealthFix.SetUpSunshine);
        }

        return IsRead(facts.SunshineSetup) || log.Level == LogLevelVerdict.Sufficient
            ? Ok(HealthSubject.SunshineLog, HealthFinding.LogReady)
            : Unknown(HealthSubject.SunshineLog, HealthFinding.LogUnknown);
    }

    private static HealthItem Settings(HealthFacts facts) =>
        facts.IsTriggerGone ? Attention(HealthSubject.SunshineSettings, HealthFinding.TriggerGone)
        : !IsRead(facts.SunshineSetup) ? Unknown(HealthSubject.SunshineSettings, HealthFinding.SettingsUnknown)
        : Has(facts, SunshineParts.Screen | SunshineParts.Commands)
            ? Attention(HealthSubject.SunshineSettings, HealthFinding.SettingsToChange, HealthFix.SetUpSunshine)
        : facts.SunshineSetup!.Note switch
        {
            SunshineNote.ProgramsNotThere => Unknown(HealthSubject.SunshineSettings, HealthFinding.SettingsWaiting),
            SunshineNote.FolderName or SunshineNote.AppsElsewhere => new(HealthSubject.SunshineSettings, HealthLevel.Info, HealthFinding.SettingsByHand),
            _ => Ok(HealthSubject.SunshineSettings, HealthFinding.SettingsReady),
        };

    private static HealthItem Controller(HealthFacts facts, bool hasSunshine)
    {
        if (facts.ViGEmBus is not { } here)
        {
            return Missing(HealthSubject.Controller, HealthFinding.ControllerMissing, ComponentId.ViGEmBus);
        }

        if (StandingOf(here, ComponentId.ViGEmBus) == ComponentStanding.Old)
        {
            return new(
                HealthSubject.Controller, HealthLevel.Attention, HealthFinding.ControllerOld, HealthFix.InstallProgram, ComponentId.ViGEmBus, here.Version);
        }

        // Without Sunshine there is nothing else to look at yet.
        return hasSunshine && !IsRead(facts.SunshineSetup) ? Unknown(HealthSubject.Controller, HealthFinding.ControllerUnknown)
            : hasSunshine && Has(facts, SunshineParts.Controller)
                ? Attention(HealthSubject.Controller, HealthFinding.ControllerToChange, HealthFix.SetUpSunshine)
            : facts.HasOldViGEmBusUpdater ? Attention(HealthSubject.Controller, HealthFinding.ControllerOldUpdater)
            : Ok(HealthSubject.Controller, HealthFinding.ControllerReady);
    }

    private static HealthItem? Apps(HealthFacts facts) =>
        !IsRead(facts.SunshineSetup) ? Unknown(HealthSubject.SunshineApps, HealthFinding.AppsUnknown)
        : Has(facts, SunshineParts.App)
            ? Attention(
                HealthSubject.SunshineApps,
                facts.SunshineSetup!.OpensPlaynite ? HealthFinding.AppsWithoutGate : HealthFinding.AppsToMake,
                HealthFix.SetUpSunshine)
        : facts.SunshineSetup!.OpensPlaynite && Has(facts, SunshineParts.Rescue)
            ? new(HealthSubject.SunshineApps, HealthLevel.Info, HealthFinding.AppsWithoutRescue, HealthFix.SetUpSunshine)
        : facts.SunshineSetup.OpensPlaynite ? Ok(HealthSubject.SunshineApps, HealthFinding.AppsReady)
        : facts.Playnite is null ? null
        : facts.SunshineSetup.Note is SunshineNote.FolderName or SunshineNote.AppsElsewhere or SunshineNote.ProgramsNotThere
            ? Unknown(HealthSubject.SunshineApps, HealthFinding.AppsUnknown)
        : Attention(HealthSubject.SunshineApps, HealthFinding.AppsMissing, HealthFix.OpenSunshinePage);

    private static HealthItem Playnite(HealthFacts facts) =>
        facts.Playnite is not { } here ? Missing(HealthSubject.Playnite, HealthFinding.PlayniteMissing, ComponentId.Playnite)
        : facts.PlayniteNow is { IsSetUp: false }
            ? Attention(HealthSubject.Playnite, HealthFinding.PlayniteNotSetUp, HealthFix.OpenPlaynite)
        : facts.PlayniteNow is { TakesController: false }
            ? Attention(HealthSubject.Playnite, HealthFinding.PlayniteIgnoresController, HealthFix.OpenPlaynite)
        : StandingOf(here, ComponentId.Playnite) == ComponentStanding.Old
            ? new(HealthSubject.Playnite, HealthLevel.Info, HealthFinding.PlayniteOld, HealthFix.InstallProgram, ComponentId.Playnite, here.Version)
        : new(HealthSubject.Playnite, HealthLevel.Ok, HealthFinding.PlayniteReady, Detail: here.Version);

    private static HealthItem Extension(HealthFacts facts) => facts.Extension switch
    {
        PlayniteExtensionState.Installed => Ok(HealthSubject.Extension, HealthFinding.ExtensionReady),
        PlayniteExtensionState.NotInstalled => Attention(HealthSubject.Extension, HealthFinding.ExtensionMissing, HealthFix.InstallExtension),
        PlayniteExtensionState.Outdated => Attention(HealthSubject.Extension, HealthFinding.ExtensionOld, HealthFix.InstallExtension),
        PlayniteExtensionState.FolderNotSet or PlayniteExtensionState.FolderInvalid => Attention(HealthSubject.Extension, HealthFinding.ExtensionNoFolder),
        _ => Unknown(HealthSubject.Extension, HealthFinding.ExtensionUnknown),
    };

    private static HealthItem Rtss(HealthFacts facts)
    {
        if (facts.Rtss is not { } here)
        {
            return facts.UsesFpsLimit
                ? Missing(HealthSubject.Rtss, HealthFinding.RtssMissing, ComponentId.Rtss)
                : new(HealthSubject.Rtss, HealthLevel.Info, HealthFinding.RtssOptional, HealthFix.InstallProgram, ComponentId.Rtss);
        }

        return facts.UsesFpsLimit && facts.RtssNow is { IsRunning: false } closed
                ? Attention(HealthSubject.Rtss, HealthFinding.RtssClosed, closed.CanStart ? HealthFix.StartRtss : HealthFix.None)
            : facts.UsesFpsLimit && facts.RtssNow is { CanWrite: false } ? Attention(HealthSubject.Rtss, HealthFinding.RtssNotAllowed, HealthFix.AllowRtss)
            : StandingOf(here, ComponentId.Rtss) == ComponentStanding.Old
                ? new(HealthSubject.Rtss, HealthLevel.Info, HealthFinding.RtssOld, HealthFix.InstallProgram, ComponentId.Rtss, here.Version)
            : new(HealthSubject.Rtss, HealthLevel.Ok, HealthFinding.RtssReady, Detail: here.Version);
    }

    /// <summary>Closing games that run as administrator is a choice of the person: only one that broke is a problem.</summary>
    private static HealthItem Administrator(HealthFacts facts) => facts.Administrator switch
    {
        ElevatedCloseSetupState.Allowed => Ok(HealthSubject.Administrator, HealthFinding.AdministratorReady),
        ElevatedCloseSetupState.Outdated or ElevatedCloseSetupState.NeedsReinstall or ElevatedCloseSetupState.Removed =>
            Attention(HealthSubject.Administrator, HealthFinding.AdministratorBroken, HealthFix.AllowAdministrator),
        ElevatedCloseSetupState.AuxiliaryMissing => Attention(HealthSubject.Administrator, HealthFinding.AdministratorAuxiliaryGone),
        ElevatedCloseSetupState.NotAllowed => new(HealthSubject.Administrator, HealthLevel.Info, HealthFinding.AdministratorOptional, HealthFix.AllowAdministrator),
        ElevatedCloseSetupState.NotAdminAccount => new(HealthSubject.Administrator, HealthLevel.Info, HealthFinding.AdministratorOtherAccount),
        _ => Unknown(HealthSubject.Administrator, HealthFinding.AdministratorUnknown),
    };

    private static HealthItem Video(HealthFacts facts)
    {
        string? card = facts.Gpus is { Count: > 0 } cards ? string.Join(" + ", cards.Select(one => one.Name).Distinct(StringComparer.Ordinal)) : null;
        return facts.Encoder switch
        {
            null => Unknown(HealthSubject.Video, HealthFinding.VideoUnknown) with { Detail = card },
            SoftwareEncoder => Attention(HealthSubject.Video, HealthFinding.VideoSoftware),
            _ => Ok(HealthSubject.Video, HealthFinding.VideoReady) with { Detail = card },
        };
    }

    /// <summary>Only for information (MK2): the profile and Moonlight decide, and a screen that is off now cannot be asked.</summary>
    private static HealthItem Hdr(HealthFacts facts)
    {
        var finding = facts.Monitors is not { Count: > 0 } screens || screens.All(screen => screen.HdrSupported is null) ? HealthFinding.HdrUnknown
            : screens.Any(screen => screen.HdrEnabled == true) ? HealthFinding.HdrOn
            : screens.Any(screen => screen.HdrSupported == true) ? HealthFinding.HdrOff
            : HealthFinding.HdrNone;
        return new HealthItem(HealthSubject.Hdr, finding == HealthFinding.HdrUnknown ? HealthLevel.Unknown : HealthLevel.Info, finding);
    }

    private static HealthItem Windows(HealthFacts facts) => facts.WindowsBuild switch
    {
        null => Unknown(HealthSubject.Windows, HealthFinding.WindowsUnknown),
        < TestedWindowsBuild => Attention(HealthSubject.Windows, HealthFinding.WindowsOld, HealthFix.OpenWindowsUpdate),
        _ => Ok(HealthSubject.Windows, HealthFinding.WindowsReady),
    };

    private static ComponentStanding StandingOf(InstalledComponent here, ComponentId id) => ComponentRule.StandingOf(here, ApprovedComponents.Of(id).Version);

    private static bool IsRead(SunshineSetupState? state) => state is { Standing: not (SunshineStanding.Missing or SunshineStanding.NotUnderstood) };

    private static bool Has(HealthFacts facts, SunshineParts parts) => facts.SunshineSetup?.Of(parts).Count > 0;

    private static HealthItem Ok(HealthSubject subject, HealthFinding finding) => new(subject, HealthLevel.Ok, finding);

    private static HealthItem Unknown(HealthSubject subject, HealthFinding finding) => new(subject, HealthLevel.Unknown, finding);

    private static HealthItem Attention(HealthSubject subject, HealthFinding finding, HealthFix fix = HealthFix.None) =>
        new(subject, HealthLevel.Attention, finding, fix);

    private static HealthItem Missing(HealthSubject subject, HealthFinding finding, ComponentId program) =>
        new(subject, HealthLevel.Attention, finding, HealthFix.InstallProgram, program);
}
