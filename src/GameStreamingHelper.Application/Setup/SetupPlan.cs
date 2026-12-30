using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Setup;

/// <summary>What the assistant can bring to the PC. The order is the one of <see cref="SetupPlan.EachPiece"/>.</summary>
[Flags]
public enum SetupPieces
{
    None = 0,
    Playnite = 1,
    Sunshine = 2,
    ViGEmBus = 4,

    /// <summary>The extension the app puts in Playnite.</summary>
    Extension = 8,
    Rtss = 16,
    All = Playnite | Sunshine | ViGEmBus | Extension | Rtss,
}

public enum SetupPieceWork
{
    /// <summary>Nothing: it is right, or the app cannot change it.</summary>
    None,
    Install,
    Update,
}

/// <summary>What the assistant can change in the app itself. The UI string is <c>Assistant.Setting.&lt;name&gt;</c>.</summary>
[Flags]
public enum SetupSettings
{
    None = 0,

    /// <summary>Reads the log where Sunshine writes it.</summary>
    SunshineLog = 1,
    StartWithWindows = 2,
    All = SunshineLog | StartWithWindows,
}

/// <summary>One thing of the "Components" step.</summary>
/// <param name="Id">Which one.</param>
/// <param name="Work">What the app would do.</param>
/// <param name="Program">Where the program stands; null for the extension.</param>
/// <param name="Extension">What was found of the extension; null for a program, or when Playnite is not here yet.</param>
public sealed record SetupPiece(SetupPieces Id, SetupPieceWork Work, ComponentState? Program = null, HealthFinding? Extension = null)
{
    /// <summary>The app does not work without it. RTSS only limits the frames.</summary>
    public bool IsRequired => Id != SetupPieces.Rtss;

    /// <summary>Missing and required: the person cannot leave it out. An update always can wait.</summary>
    public bool IsLocked => IsRequired && Work == SetupPieceWork.Install;

    /// <summary>It is on the PC, whatever the version.</summary>
    public bool IsThere => Program is { } program ? program.Standing != ComponentStanding.Missing : Extension is HealthFinding.ExtensionReady or HealthFinding.ExtensionOld;
}

/// <summary>What the person left chosen: everything, until they say otherwise.</summary>
public sealed record SetupChoice(
    SetupPieces Pieces = SetupPieces.All, SunshineParts Parts = SunshineParts.All, SetupSettings Settings = SetupSettings.All);

/// <summary>What "Apply" does: only what was chosen and has something to do.</summary>
/// <param name="Pieces">What to install or update.</param>
/// <param name="Sunshine">What changes in Sunshine.</param>
/// <param name="Settings">What changes in the app.</param>
/// <param name="Covers">The pictures of the applications made in Sunshine; they are not counted apart.</param>
public sealed record SetupWork(
    IReadOnlyList<SetupPiece> Pieces, IReadOnlyList<SunshineChange> Sunshine, IReadOnlyList<SetupSettings> Settings, SunshineParts Covers = SunshineParts.None)
{
    public int Count => Pieces.Count + Sunshine.Count + Settings.Count;

    /// <summary>Windows will ask for the administrator (P4: once).</summary>
    public bool NeedsAdministrator => Sunshine.Count > 0 || Pieces.Any(piece => piece.Program is { } program && ApprovedComponents.Of(program.Id).ForAllUsers);

    public SunshineParts Parts => Sunshine.Aggregate(Covers, (all, change) => all | SunshineSetup.PartOf(change));
}

/// <summary>
/// What the assistant proposes (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5): a rule over what was read, which changes
/// nothing (P8).
/// </summary>
/// <param name="Pieces">All of them, also the ones with nothing to do.</param>
/// <param name="Sunshine">What would change in Sunshine, with the pieces above on the PC.</param>
/// <param name="Settings">What would change in the app.</param>
public sealed record SetupPlan(IReadOnlyList<SetupPiece> Pieces, SunshineSetupState Sunshine, IReadOnlyList<SetupSettings> Settings)
{
    /// <summary>In the order of the screen.</summary>
    public static readonly IReadOnlyList<SetupPieces> EachPiece =
        [SetupPieces.Playnite, SetupPieces.Sunshine, SetupPieces.ViGEmBus, SetupPieces.Extension, SetupPieces.Rtss];

    /// <param name="programs">The four programs.</param>
    /// <param name="items">What <see cref="HealthRule"/> found.</param>
    /// <param name="sunshine">What would change in Sunshine with the missing programs here (<see cref="SunshineSetupService.Foresee"/>).</param>
    /// <param name="startsWithWindows">Null when it could not be read: then nothing is said of it.</param>
    public static SetupPlan For(
        IReadOnlyList<ComponentState> programs, IReadOnlyList<HealthItem> items, SunshineSetupState sunshine, bool? startsWithWindows)
    {
        ArgumentNullException.ThrowIfNull(programs);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(sunshine);

        List<SetupSettings> settings = [];
        if (items.Any(item => item.Fix == HealthFix.UseSunshineLog) || programs.Any(program => program is { Id: ComponentId.Sunshine, Standing: ComponentStanding.Missing }))
        {
            settings.Add(SetupSettings.SunshineLog);
        }

        if (startsWithWindows == false)
        {
            settings.Add(SetupSettings.StartWithWindows);
        }

        return new SetupPlan([.. EachPiece.Select(id => PieceOf(id, programs, items))], sunshine, settings);
    }

    public SetupWork Of(SetupChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return new SetupWork(
            [.. Pieces.Where(piece => piece.Work != SetupPieceWork.None && (piece.IsLocked || choice.Pieces.HasFlag(piece.Id)))],
            Sunshine.Of(choice.Parts),
            [.. Settings.Where(setting => choice.Settings.HasFlag(setting))],
            Sunshine.CoversIn(choice.Parts));
    }

    private static SetupPiece PieceOf(SetupPieces id, IReadOnlyList<ComponentState> programs, IReadOnlyList<HealthItem> items)
    {
        if (id == SetupPieces.Extension)
        {
            var found = items.FirstOrDefault(item => item.Subject == HealthSubject.Extension);
            return new SetupPiece(id, WorkOf(found), Extension: found?.Finding);
        }

        var program = programs.Single(state => state.Id == ProgramOf(id));
        return new SetupPiece(id, WorkOf(program.Standing), program);
    }

    private static SetupPieceWork WorkOf(ComponentStanding standing) => standing switch
    {
        ComponentStanding.Missing => SetupPieceWork.Install,
        ComponentStanding.Old => SetupPieceWork.Update,
        _ => SetupPieceWork.None,
    };

    // No line about the extension: there is no Playnite yet, and it goes in after it.
    private static SetupPieceWork WorkOf(HealthItem? extension) => extension switch
    {
        null or { Finding: HealthFinding.ExtensionMissing } => SetupPieceWork.Install,
        { Finding: HealthFinding.ExtensionOld } => SetupPieceWork.Update,
        _ => SetupPieceWork.None,
    };

    private static ComponentId ProgramOf(SetupPieces id) => id switch
    {
        SetupPieces.Playnite => ComponentId.Playnite,
        SetupPieces.Sunshine => ComponentId.Sunshine,
        SetupPieces.ViGEmBus => ComponentId.ViGEmBus,
        SetupPieces.Rtss => ComponentId.Rtss,
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };
}
