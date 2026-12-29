namespace GameStreamingHelper.Protocol;

/// <summary>What the assistant asks the auxiliary for in a single prompt (docs/adr/0017-fechar-jogo-de-administrador.md, section 13).</summary>
/// <param name="Sid">The account that clicked.</param>
/// <param name="Fingerprint">Of the files of Sunshine the person saw; null when there was no Sunshine to see.</param>
/// <param name="Programs">To install, in the order of <see cref="ComponentSetupContract.Installable"/>.</param>
/// <param name="Parts">To change in Sunshine, after that.</param>
public sealed record PcSetupOrder(string Sid, string? Fingerprint, IReadOnlyList<ApprovedComponent> Programs, SunshineParts Parts);

/// <summary>
/// What the app and the auxiliary agree on for installing programs and changing Sunshine with one administrator prompt (P4;
/// docs/adr/0017-fechar-jogo-de-administrador.md, section 13). It adds nothing the auxiliary could not already do: the same names as
/// <see cref="ComponentSetupContract"/> and <see cref="SunshineSetupContract"/>, one after the other.
/// </summary>
public static class PcSetupContract
{
    /// <summary>Run elevated, through UAC, followed by the SID of the account that clicked, the fingerprint of the files the person saw or
    /// <see cref="NewSunshine"/>, and the names of the programs and of the parts.</summary>
    public const string Verb = "set-up-pc";

    /// <summary>There was no Sunshine to see: only good for the one this same run installs.</summary>
    public const string NewSunshine = "new";

    /// <summary>The arguments after the verb: null unless they have at least one program and one part, all of them known, none of them twice.</summary>
    public static PcSetupOrder? Read(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Count < 4)
        {
            return null;
        }

        (string sid, string seen) = (arguments[0], arguments[1]);
        // No program has the name of a part, so each name is of one of the two, and the rest refuses what nobody knows.
        string[] names = [.. arguments.Skip(2)];
        string[] ofPrograms = [.. names.Where(name => ComponentSetupContract.Installable.Any(program => ComponentSetupContract.NameOf(program.Id) == name))];
        if (ComponentSetupContract.Read([sid, .. ofPrograms]) is not var (_, programs)
            || SunshineSetupContract.ReadApply([sid, seen, .. names.Where(name => !ofPrograms.Contains(name))]) is not var (_, _, parts))
        {
            return null;
        }

        bool isNew = seen == NewSunshine;
        return isNew && !programs.Any(program => program.Id == ComponentId.Sunshine) ? null : new PcSetupOrder(sid, isNew ? null : seen, programs, parts);
    }
}

/// <summary>The exit code of <see cref="PcSetupContract.Verb"/>: one outcome for each program, as <see cref="ComponentSetupAnswer"/> has them, and
/// how the change in Sunshine ended. When everything was refused it is one of <see cref="ElevatedCloseSetupExitCode"/> instead.</summary>
public static class PcSetupAnswer
{
    private const int Marker = 0x0E05_0000;
    private const int MarkerMask = unchecked((int)0xFFFF_0000);

    // Of Playnite, which never needs an administrator.
    private const int Shift = (int)ComponentId.Playnite * 4;
    private const int Mask = 0xF << Shift;

    private const int NotTried = 0;
    private const int Done = 1;
    private const int Other = 15;

    // The codes of Sunshine begin at 60: from 2 on they fit in the four bits.
    private const int Before = (int)SunshineSetupExitCode.DoneInPart - 2;

    /// <param name="programs">What <see cref="ComponentSetupAnswer.Of"/> gave.</param>
    /// <param name="sunshine">How the change ended; null when it was not even tried.</param>
    public static int Of(int programs, int? sunshine) => Marker | (programs & ~MarkerMask & ~Mask) | (Small(sunshine) << Shift);

    /// <summary>The two answers, each as if it had been asked for alone.</summary>
    public static (int Programs, int? Sunshine) Read(int exitCode)
    {
        if ((exitCode & MarkerMask) != Marker)
        {
            // Nothing of this verb ends with zero, which alone would mean that Sunshine was changed.
            return (exitCode, exitCode == (int)SunshineSetupExitCode.Done ? (int)ElevatedCloseSetupExitCode.UnexpectedError : exitCode);
        }

        int small = (exitCode & Mask) >> Shift;
        return (
            ComponentSetupAnswer.WithMarker(exitCode & ~MarkerMask & ~Mask),
            small switch
            {
                NotTried => null,
                Done => (int)SunshineSetupExitCode.Done,
                Other => (int)ElevatedCloseSetupExitCode.UnexpectedError,
                _ => small + Before,
            });
    }

    private static int Small(int? sunshine) => sunshine switch
    {
        null => NotTried,
        (int)SunshineSetupExitCode.Done => Done,
        >= (int)SunshineSetupExitCode.DoneInPart and < Before + Other => sunshine.Value - Before,
        _ => Other,
    };
}
