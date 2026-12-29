namespace GameStreamingHelper.Domain.Programs;

/// <summary>What to do with one program of the fixed folder.</summary>
public enum FixedProgramStep
{
    /// <summary>Nothing: it is right, or it did not come with this app.</summary>
    Leave,

    /// <summary>Put the one that came with the app in its place.</summary>
    Put,

    /// <summary>This same file was there and someone took it away: it is not put back.</summary>
    StayGone,
}

/// <summary>
/// The two programs Sunshine runs live in a folder of their own, which no update and no uninstall touches
/// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 2). The app keeps them equal to the ones it came with.
/// </summary>
public static class FixedProgramRule
{
    /// <summary>Inside the data folder.</summary>
    public const string FolderName = "bin";

    public static IReadOnlyList<string> Files { get; } = [ProductName.TriggerProgram + ".exe", ProductName.LaunchWaitProgram + ".exe"];

    /// <param name="bundled">What the file that came with the app contains, as a hash; null when it did not come.</param>
    /// <param name="inPlace">The same for the file in the fixed folder; null when it is not there.</param>
    /// <param name="lastPut">What the app put there the last time; null when it never did.</param>
    public static FixedProgramStep Next(string? bundled, string? inPlace, string? lastPut)
    {
        if (bundled is null || bundled == inPlace)
        {
            return FixedProgramStep.Leave;
        }

        // Usually the antivirus. Putting it back would be a fight with it (ADR 0061, section 3); a new version is another file.
        return inPlace is null && bundled == lastPut ? FixedProgramStep.StayGone : FixedProgramStep.Put;
    }
}
