using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Sunshine;

/// <summary>How a change in the configuration of Sunshine ended.</summary>
public enum SunshineSetupOutcome
{
    Done,

    /// <summary>Undone, except for what the person changed since then, what would leave Sunshine without a program to run, or the administrator
    /// the Trigger once had.</summary>
    DoneInPart,

    /// <summary>The person, or Windows, said no to the administrator prompt.</summary>
    NotAllowed,

    /// <summary>Another account approved the prompt.</summary>
    OtherAccount,

    /// <summary>There is no Sunshine this app can set up.</summary>
    NoSunshine,

    /// <summary>The files changed after the app read them.</summary>
    Changed,
    StreamOn,

    /// <summary>One of the files was not understood.</summary>
    NotUnderstood,

    /// <summary>The Trigger or the gate is not in its folder.</summary>
    ProgramMissing,

    /// <summary>It went wrong and part of the change is there; undoing takes it back.</summary>
    LeftInPart,

    /// <summary>The files are as they were, but Sunshine did not open again.</summary>
    SunshineClosed,

    /// <summary>Anything else. Sunshine is as it was.</summary>
    Failed,
}

/// <param name="Outcome">How it ended.</param>
/// <param name="Code">The exit code, for the log; null when there is none.</param>
public sealed record SunshineSetupResult(SunshineSetupOutcome Outcome, int? Code);

/// <summary>What the app sees of Sunshine.</summary>
/// <param name="IsInstalled">There is a Sunshine this app can set up.</param>
/// <param name="Files">Its files; null when they could not be read.</param>
/// <param name="CanUndo">The app changed something before.</param>
/// <param name="UsesAmd">Sunshine says it uses the video encoder of an AMD card.</param>
/// <param name="HasViGEmBus">The driver Sunshine creates the controller with is on the PC.</param>
/// <param name="HasPlaynite">The gate would find a Playnite to open.</param>
public sealed record SunshineLook(
    bool IsInstalled, SunshineFiles? Files, bool CanUndo, bool UsesAmd = false, bool HasViGEmBus = false, bool HasPlaynite = false);

/// <summary>The configuration of Sunshine on this PC. Reading needs no administrator; changing asks for it once (P4).</summary>
public interface ISunshineConfiguration
{
    SunshineLook Look();

    /// <param name="files">What the person saw: with anything else on the PC, nothing is changed.</param>
    /// <param name="parts">What the person chose.</param>
    /// <param name="cancellationToken">Stops waiting. What already began goes on by itself.</param>
    Task<SunshineSetupResult> ApplyAsync(SunshineFiles files, SunshineParts parts, CancellationToken cancellationToken);

    /// <param name="files">What is on the PC.</param>
    /// <param name="cancellationToken">Stops waiting. What already began goes on by itself.</param>
    Task<SunshineSetupResult> UndoAsync(SunshineFiles files, CancellationToken cancellationToken);
}
