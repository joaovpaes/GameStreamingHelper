namespace GameStreamingHelper.Domain;

/// <summary>
/// The app's name, written once (docs/adr/0071-nome-game-streaming-helper.md, NM1). The programs find each other, their files and
/// their windows by these names. Protocol cannot see this class, so <c>ChannelPipe</c> and <c>ElevatedCloseContract</c> keep
/// theirs, and a test holds them to the same one.
/// </summary>
public static class ProductName
{
    /// <summary>What a person reads.</summary>
    public const string Display = "Game Streaming Helper";

    /// <summary>What the computer reads: the program, the data folder, the start with Windows, the named objects.</summary>
    public const string Id = "GameStreamingHelper";

    /// <summary>The name of the installer's package, and so of the folder it owns: installing empties that folder and uninstalling deletes
    /// it. Never the name of the data folder, which is <see cref="Id"/>: it would take the person's profiles. It never changes after the
    /// first version with an installer (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 1).</summary>
    public const string InstallerId = Id + "App";

    /// <summary><see cref="Id"/> for the names of files the person sees or that last a moment.</summary>
    public const string LowerId = "gamestreaminghelper";

    /// <summary>The <see cref="Id"/> of the versions up to <c>v0.2.0-rc.1</c>: what they left on the PC is found by it. It never
    /// changes again (ADR 0071, NM2).</summary>
    public const string OldId = "SunshineHelper";

    public const string TriggerProgram = Id + ".Trigger";

    public const string ElevatedProgram = Id + ".Elevated";

    public const string LaunchWaitProgram = Id + ".LaunchWait";

    /// <summary>Apart from <see cref="Id"/>: the page of the project can move without the programs changing.</summary>
    public const string RepositoryUrl = "https://github.com/joaovpaes/GameStreamingHelper";
}
