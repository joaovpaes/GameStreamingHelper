using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Sunshine;

/// <summary>Where the configuration of Sunshine stands.</summary>
public enum SunshineStanding
{
    /// <summary>There is no Sunshine this app can set up.</summary>
    Missing,

    /// <summary>Its files could not be read or understood.</summary>
    NotUnderstood,

    /// <summary>There is something to change for the app to work.</summary>
    ToChange,

    /// <summary>Nothing to change, but no application of Sunshine calls the Trigger: it has none that opens Playnite in full screen.</summary>
    NoPlaynite,

    /// <summary>Everything is as the app needs; only a recommendation is left.</summary>
    Suggestion,

    /// <summary>Everything is as the app needs.</summary>
    Ready,
}

/// <summary>Why something is left out.</summary>
public enum SunshineNote
{
    None,

    /// <summary>The Trigger and the gate are not in their folder yet.</summary>
    ProgramsNotThere,

    /// <summary>Sunshine could not run them from their folder, because of the name of the folder of the person.</summary>
    FolderName,

    /// <summary>Sunshine keeps its applications in another file.</summary>
    AppsElsewhere,

    /// <summary>No application of Sunshine opens Playnite, and there is no Playnite on the PC to make one for.</summary>
    NoPlaynite,

    /// <summary>No application of Sunshine opens Playnite, and another one has its name.</summary>
    NameTaken,

    /// <summary>The driver of the controller is not on the PC: Sunshine told to use it would create no controller at all.</summary>
    NoViGEmBus,
}

/// <summary>How the last thing the person asked for ended. The UI string is <c>SunshineSetup.Answer.&lt;name&gt;</c>.</summary>
public enum SunshineAnswer
{
    Applied,
    Undone,
    UndoneInPart,
    NotAllowed,
    OtherAccount,
    NoSunshine,
    Changed,
    StreamOn,
    NotUnderstood,
    ProgramMissing,
    LeftInPart,
    SunshineClosed,
    Failed,
}

/// <summary>What the card of Sunshine shows (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E52).</summary>
/// <param name="Standing">Where the configuration stands.</param>
/// <param name="Changes">What would change, in order.</param>
/// <param name="Note">Why something is left out; only the first reason, in the order of <see cref="SunshineNote"/>.</param>
/// <param name="CanUndo">The app changed something before, and it can be taken back.</param>
/// <param name="Answer">How the last request ended; null after a new look.</param>
/// <param name="OpensPlaynite">Some application of Sunshine opens Playnite in full screen, or already calls the Trigger.</param>
public sealed record SunshineSetupState(
    SunshineStanding Standing,
    IReadOnlyList<SunshineChange> Changes,
    SunshineNote Note = SunshineNote.None,
    bool CanUndo = false,
    SunshineAnswer? Answer = null,
    bool OpensPlaynite = false)
{
    /// <summary>The changes of one part, or of several.</summary>
    public IReadOnlyList<SunshineChange> Of(SunshineParts parts) => [.. Changes.Where(change => parts.HasFlag(SunshineSetup.PartOf(change)))];
}
