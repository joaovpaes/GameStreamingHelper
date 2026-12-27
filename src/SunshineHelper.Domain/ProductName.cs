namespace SunshineHelper.Domain;

/// <summary>
/// The app's name, written once (docs/adr/0071-nome-game-streaming-helper.md, NM1). The programs find each other, their files and
/// their windows by these names. Protocol cannot see this class, so <c>ChannelPipe</c> and <c>ElevatedCloseContract</c> keep
/// theirs, and a test holds them to the same one.
/// </summary>
public static class ProductName
{
    /// <summary>What a person reads.</summary>
    public const string Display = "SunshineHelper";

    /// <summary>What the computer reads: the program, the data folder, the start with Windows, the named objects.</summary>
    public const string Id = "SunshineHelper";

    /// <summary><see cref="Id"/> for the names of files the person sees or that last a moment.</summary>
    public const string LowerId = "sunshinehelper";

    public const string TriggerProgram = Id + ".Trigger";

    public const string ElevatedProgram = Id + ".Elevated";

    public const string LaunchWaitProgram = Id + ".LaunchWait";

    /// <summary>Apart from <see cref="Id"/>: the repository changes its name on another day (NM6).</summary>
    public const string RepositoryUrl = "https://github.com/joaovpaes/SunshineHelper";
}
