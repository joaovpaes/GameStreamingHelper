using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Health;

/// <summary>What the Health screen has a line for, in its order. The UI string is <c>Health.Subject.&lt;name&gt;</c>.</summary>
public enum HealthSubject
{
    Sunshine,
    SunshineLog,
    SunshineSettings,
    Controller,
    SunshineApps,
    Playnite,
    Extension,
    Rtss,
    Administrator,
    Video,
    Hdr,
    Windows,
}

/// <summary>How much a line matters.</summary>
public enum HealthLevel
{
    Ok,

    /// <summary>Good to know; nothing is wrong.</summary>
    Info,

    /// <summary>It could not be read. Never said as a problem (P8).</summary>
    Unknown,

    /// <summary>Something the app needs is not right.</summary>
    Attention,
}

/// <summary>What was found. The UI string is <c>Health.Finding.&lt;name&gt;</c>, with <see cref="HealthItem.Detail"/> in it when there is one.</summary>
public enum HealthFinding
{
    SunshineReady,
    SunshineMissing,

    /// <summary>One is running that no official installer put on the PC.</summary>
    SunshineUnknown,

    /// <summary>Not the official Sunshine, or a test version of it (ADR 0041).</summary>
    SunshineNotOfficial,
    SunshineClosed,
    SunshineOld,

    /// <summary>Of the old installer, which the approved one does not take over.</summary>
    SunshineOldByHand,

    /// <summary>Newer than the one the app was tested with.</summary>
    SunshineNewer,

    LogReady,
    LogNotSet,
    LogGone,
    LogShort,
    LogUnknown,

    SettingsReady,
    SettingsToChange,

    /// <summary>The Trigger or the gate is still on its way to the fixed folder.</summary>
    SettingsWaiting,

    /// <summary>The app cannot make the change on this PC; the guide says how.</summary>
    SettingsByHand,
    SettingsUnknown,

    /// <summary>Sunshine runs a Trigger that is gone, probably taken by the antivirus: no stream opens (P3).</summary>
    TriggerGone,

    ControllerReady,
    ControllerMissing,

    /// <summary>ViGEmBus before the approved version, which looks for updates at an address that is no longer good (CT3).</summary>
    ControllerOld,

    /// <summary>ViGEmBus is right, but the updater of an old one stayed on the PC (CT3).</summary>
    ControllerOldUpdater,
    ControllerToChange,
    ControllerUnknown,

    AppsReady,
    AppsMissing,

    /// <summary>No application of Sunshine opens Playnite, and the app can make one.</summary>
    AppsToMake,

    /// <summary>One opens Playnite without the gate: with Playnite already open, closing it does not end the stream (ADR 0062).</summary>
    AppsWithoutGate,

    /// <summary>Playnite opens, and the application of the rescue mode is not there yet (E13). It works without it.</summary>
    AppsWithoutRescue,
    AppsUnknown,

    PlayniteReady,
    PlayniteMissing,
    PlayniteOld,

    /// <summary>Its first setup was not finished, and until then its full screen does not open.</summary>
    PlayniteNotSetUp,

    /// <summary>Its full screen was told to ignore the controller.</summary>
    PlayniteIgnoresController,

    ExtensionReady,
    ExtensionMissing,
    ExtensionOld,
    ExtensionNoFolder,
    ExtensionUnknown,

    RtssReady,
    RtssMissing,

    /// <summary>Not on the PC, and no profile limits the frames.</summary>
    RtssOptional,
    RtssClosed,
    RtssNotAllowed,
    RtssOld,

    AdministratorReady,
    AdministratorOptional,
    AdministratorBroken,
    AdministratorAuxiliaryGone,
    AdministratorOtherAccount,
    AdministratorUnknown,

    VideoReady,

    /// <summary>Sunshine uses the processor: it found no card with an encoder, which it asks for.</summary>
    VideoSoftware,
    VideoUnknown,

    HdrOn,
    HdrOff,
    HdrNone,
    HdrUnknown,

    WindowsReady,

    /// <summary>Older than the one the app is made and tested on (ADR 0051).</summary>
    WindowsOld,
    WindowsUnknown,
}

/// <summary>What the button of a line does.</summary>
public enum HealthFix
{
    None,

    /// <summary>Downloads and installs <see cref="HealthItem.Program"/>.</summary>
    InstallProgram,

    /// <summary>Makes the changes of the "Sunshine settings" card.</summary>
    SetUpSunshine,

    /// <summary>Points the app at the log Sunshine writes.</summary>
    UseSunshineLog,
    OpenSunshinePage,

    /// <summary>What is left is up to the person, inside Playnite.</summary>
    OpenPlaynite,
    InstallExtension,
    StartRtss,
    AllowRtss,
    AllowAdministrator,
    OpenWindowsUpdate,
}

/// <summary>One line of the Health screen.</summary>
/// <param name="Subject">What it is about.</param>
/// <param name="Level">How much it matters.</param>
/// <param name="Finding">What was found.</param>
/// <param name="Fix">What the app can do about it.</param>
/// <param name="Program">For <see cref="HealthFix.InstallProgram"/>, which one.</param>
/// <param name="Detail">A version or a name, for the text; null when it has none.</param>
public sealed record HealthItem(
    HealthSubject Subject, HealthLevel Level, HealthFinding Finding, HealthFix Fix = HealthFix.None, ComponentId? Program = null, string? Detail = null);
