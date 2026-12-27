namespace GameStreamingHelper.Application.CloseGame;

/// <summary>Which program the scheduled task runs
/// (docs/adr/0061-auxiliar-elevado-separado-do-trigger.md, section 2).</summary>
public enum ElevatedCloseTaskTarget
{
    /// <summary>The auxiliary in the protected install folder; the only one the app uses.</summary>
    Current,

    /// <summary>Anything else, or an action that could not be read.</summary>
    Other,
}

/// <summary>Classifies the program of the scheduled task.</summary>
public static class ElevatedCloseTaskTargets
{
    /// <summary>Compares the task's program (quoted or not) with the installed copy. The text must
    /// be the full path itself: nothing is resolved or normalized, so any other spelling is
    /// <see cref="ElevatedCloseTaskTarget.Other"/>.</summary>
    public static ElevatedCloseTaskTarget Classify(string? actionPath, string installedPath) =>
        string.Equals(actionPath?.Trim().Trim('"'), installedPath, StringComparison.OrdinalIgnoreCase)
            ? ElevatedCloseTaskTarget.Current
            : ElevatedCloseTaskTarget.Other;
}
