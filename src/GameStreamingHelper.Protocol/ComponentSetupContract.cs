namespace GameStreamingHelper.Protocol;

/// <summary>
/// What the app and the auxiliary agree on for installing the approved programs for the whole PC
/// (docs/adr/0017-fechar-jogo-de-administrador.md, section 11). The auxiliary only ever receives names from here, never a path.
/// </summary>
public static class ComponentSetupContract
{
    /// <summary>Installs the named programs. Run elevated, through UAC, followed by the SID of the account that clicked and the names.</summary>
    public const string Verb = "install-programs";

    /// <summary>The folder of the app's data, in the local application data of the person.</summary>
    public const string DataFolderName = ElevatedCloseContract.InstallFolderName;

    /// <summary>Where the app leaves the downloaded files, inside <see cref="DataFolderName"/>. The auxiliary copies them from there and
    /// checks the copy: anyone running as the person can write in it.</summary>
    public const string DownloadsFolderName = "downloads";

    /// <summary>The program that waits while something is streamed. With it running nothing is installed (P1).</summary>
    public const string GateProcessName = ElevatedCloseContract.InstallFolderName + ".LaunchWait";

    /// <summary>The programs that need an administrator, in the order they are installed.</summary>
    public static IReadOnlyList<ApprovedComponent> Installable { get; } = [.. ApprovedComponents.All.Where(component => component.ForAllUsers)];

    /// <summary>The name of a program in the arguments.</summary>
    public static string NameOf(ComponentId id) => id.ToString().ToLowerInvariant();

    /// <summary>The arguments after the verb: null unless they are one SID and one or more known names, none of them twice. In the order of
    /// <see cref="Installable"/>.</summary>
    public static (string Sid, IReadOnlyList<ApprovedComponent> Programs)? Read(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Count < 2)
        {
            return null;
        }

        List<string> names = [.. arguments.Skip(1)];
        List<ApprovedComponent> programs = [.. Installable.Where(component => names.Contains(NameOf(component.Id), StringComparer.Ordinal))];
        return programs.Count == names.Count ? (arguments[0], programs) : null;
    }
}

/// <summary>How the installation of one program went, as the auxiliary tells it.</summary>
public enum ComponentSetupOutcome
{
    /// <summary>It was not asked for.</summary>
    NotAsked = 0,
    Done = 1,

    /// <summary>Installed; Windows has to restart before it works.</summary>
    RestartNeeded = 2,

    /// <summary>The downloaded file is not there, or is not the approved one.</summary>
    WrongFile = 3,

    /// <summary>Files of the program are in use: its installer would ask to restart the PC.</summary>
    InUse = 4,

    /// <summary>A stream began.</summary>
    StreamOn = 5,

    /// <summary>Windows is installing something else.</summary>
    Busy = 6,
    Failed = 7,
}

/// <summary>The exit code of <see cref="ComponentSetupContract.Verb"/>: one outcome for each program. When everything was refused it is one
/// of <see cref="ElevatedCloseSetupExitCode"/> instead.</summary>
public static class ComponentSetupAnswer
{
    // Above every other exit code of the auxiliary, and unlike the ones Windows gives a program that broke.
    private const int Marker = 0x0E21_0000;
    private const int MarkerMask = unchecked((int)0xFFFF_0000);
    private const int BitsEach = 4;
    private const int OutcomeMask = (1 << BitsEach) - 1;

    public static int Of(IReadOnlyDictionary<ComponentId, ComponentSetupOutcome> outcomes)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        return outcomes.Aggregate(Marker, (code, pair) => code | ((int)pair.Value << ShiftOf(pair.Key)));
    }

    /// <summary>Null when the code is not an answer about each program.</summary>
    public static ComponentSetupOutcome? For(ComponentId id, int exitCode) =>
        IsAnswer(exitCode) ? (ComponentSetupOutcome)((exitCode >> ShiftOf(id)) & OutcomeMask) : null;

    /// <summary>The code is an answer about each program, not a refusal of everything.</summary>
    public static bool IsAnswer(int exitCode) => (exitCode & MarkerMask) == Marker;

    /// <summary>The outcomes of <see cref="PcSetupAnswer"/>, as this one has them.</summary>
    internal static int WithMarker(int outcomes) => Marker | outcomes;

    private static int ShiftOf(ComponentId id) => (int)id * BitsEach;
}
