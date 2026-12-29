using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Sunshine;

/// <summary>Where the configuration of Sunshine stands.</summary>
public enum SunshineStanding
{
    /// <summary>There is no Sunshine this app can set up.</summary>
    Missing,

    /// <summary>Its files could not be read or understood.</summary>
    NotUnderstood,

    /// <summary>There is something to change.</summary>
    ToChange,

    /// <summary>Nothing to change, but no application of Sunshine calls the Trigger: it has none that opens Playnite in full screen.</summary>
    NoPlaynite,

    /// <summary>Everything is as the app needs.</summary>
    Ready,
}

/// <summary>Why the commands of Sunshine, or part of them, are left out.</summary>
public enum SunshineCommandsNote
{
    None,

    /// <summary>The Trigger and the gate are not in their folder yet.</summary>
    ProgramsNotThere,

    /// <summary>Sunshine could not run them from their folder, because of the name of the folder of the person.</summary>
    FolderName,

    /// <summary>Sunshine keeps its applications in another file.</summary>
    AppsElsewhere,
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
/// <param name="Note">Why something about the commands is left out.</param>
/// <param name="CanUndo">The app changed something before, and it can be taken back.</param>
/// <param name="Answer">How the last request ended; null after a new look.</param>
public sealed record SunshineSetupState(
    SunshineStanding Standing,
    IReadOnlyList<SunshineChange> Changes,
    SunshineCommandsNote Note = SunshineCommandsNote.None,
    bool CanUndo = false,
    SunshineAnswer? Answer = null)
{
    /// <summary>The part of the choice a change belongs to.</summary>
    public static SunshineParts PartOf(SunshineChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return change.Kind == SunshineChangeKind.Option ? SunshineParts.Screen : SunshineParts.Commands;
    }

    /// <summary>The changes of one part, or of both.</summary>
    public IReadOnlyList<SunshineChange> Of(SunshineParts parts) => [.. Changes.Where(change => parts.HasFlag(PartOf(change)))];
}
