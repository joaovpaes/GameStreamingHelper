namespace GameStreamingHelper.Application.Settings;

/// <summary>What came from the folder of the app's old name (docs/adr/0071-nome-game-streaming-helper.md, item 3).</summary>
/// <param name="Left">Records of a pending session that stayed, because the new app has its own.</param>
/// <param name="Skipped">Old backups that did not open.</param>
/// <param name="Failure">The file that stopped it and the kind of error; the app must not go on then: it would start with empty
/// settings, or take a screen already changed for the person's own.</param>
public sealed record OldDataResult(int Copied, int Moved, int Left, int Skipped, string? Failure)
{
    public static OldDataResult Nothing { get; } = new(0, 0, 0, 0, null);
}
