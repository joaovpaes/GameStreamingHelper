using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Sunshine;

/// <summary>What the app says to the auxiliary that changes Sunshine as administrator, and what its answer means
/// (docs/adr/0017-fechar-jogo-de-administrador.md, section 12).</summary>
public static class SunshineRequest
{
    private static readonly SunshineParts[] _parts = [SunshineParts.Screen, SunshineParts.Commands];

    /// <param name="sid">The account that clicked: the auxiliary refuses when another one approved the prompt.</param>
    /// <param name="files">What the person saw.</param>
    /// <param name="parts">What the person chose.</param>
    public static string Apply(string sid, SunshineFiles files, SunshineParts parts)
    {
        ArgumentNullException.ThrowIfNull(files);
        return string.Join(
            ' ',
            [SunshineSetupContract.ApplyVerb, sid, files.Fingerprint, .. _parts.Where(part => parts.HasFlag(part)).Select(SunshineSetupContract.NameOf)]);
    }

    public static string Undo(string sid, SunshineFiles files)
    {
        ArgumentNullException.ThrowIfNull(files);
        return string.Join(' ', SunshineSetupContract.UndoVerb, sid, files.Fingerprint);
    }

    /// <param name="exitCode">Null when the prompt was refused.</param>
    public static SunshineSetupOutcome OutcomeOf(int? exitCode) => exitCode switch
    {
        null => SunshineSetupOutcome.NotAllowed,
        (int)ElevatedCloseSetupExitCode.OtherAccount => SunshineSetupOutcome.OtherAccount,
        (int)SunshineSetupExitCode.Done or (int)SunshineSetupExitCode.NothingToUndo => SunshineSetupOutcome.Done,
        (int)SunshineSetupExitCode.DoneInPart => SunshineSetupOutcome.DoneInPart,
        (int)SunshineSetupExitCode.NotFound => SunshineSetupOutcome.NoSunshine,
        (int)SunshineSetupExitCode.Changed => SunshineSetupOutcome.Changed,
        (int)SunshineSetupExitCode.StreamOn => SunshineSetupOutcome.StreamOn,
        (int)SunshineSetupExitCode.Unreadable => SunshineSetupOutcome.NotUnderstood,
        (int)SunshineSetupExitCode.ProgramMissing => SunshineSetupOutcome.ProgramMissing,
        (int)SunshineSetupExitCode.NotPutBack => SunshineSetupOutcome.LeftInPart,
        (int)SunshineSetupExitCode.NotRunning => SunshineSetupOutcome.SunshineClosed,
        _ => SunshineSetupOutcome.Failed,
    };
}
