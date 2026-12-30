namespace GameStreamingHelper.Protocol;

/// <summary>
/// The pictures Moonlight shows for the applications the app makes (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E13g). The
/// person chooses one by its name, and the auxiliary gets no more than that name: which file it is, it works out by itself. The app puts the
/// files there.
/// </summary>
public static class SunshineCovers
{
    public const SunshineParts OfPlaynite = SunshineParts.PlayniteBrand | SunshineParts.PlayniteGreen | SunshineParts.PlayniteScreen | Own;
    public const SunshineParts OfRescue = SunshineParts.RescueBrand | SunshineParts.RescueGreen | SunshineParts.RescueScreen;
    public const SunshineParts All = OfPlaynite | OfRescue;

    /// <summary>A picture of the person.</summary>
    public const SunshineParts Own = SunshineParts.PlayniteOwn | SunshineParts.PlayniteOwnOther;

    /// <summary>Inside the folder of the Trigger and of the gate.</summary>
    public const string Folder = "covers";

    /// <summary>Every one, the usual one of each application first.</summary>
    public static IReadOnlyList<SunshineParts> Each { get; } =
    [
        SunshineParts.PlayniteBrand, SunshineParts.PlayniteGreen, SunshineParts.PlayniteScreen, SunshineParts.PlayniteOwn, SunshineParts.PlayniteOwnOther,
        SunshineParts.RescueBrand, SunshineParts.RescueGreen, SunshineParts.RescueScreen,
    ];

    public static string FileOf(SunshineParts cover) => SunshineSetupContract.NameOf(cover) + ".png";

    /// <summary>The cover a path of Sunshine leads to; none for any other picture.</summary>
    public static SunshineParts At(string? path) =>
        Each.FirstOrDefault(cover => path?.EndsWith($@"\{Folder}\{FileOf(cover)}", StringComparison.OrdinalIgnoreCase) == true);

    /// <summary>The one of <paramref name="parts"/> for this application; none when none was chosen.</summary>
    /// <param name="application"><see cref="OfPlaynite"/> or <see cref="OfRescue"/>.</param>
    /// <param name="parts">What the person chose.</param>
    public static SunshineParts ChosenIn(SunshineParts application, SunshineParts parts) => Each.FirstOrDefault(cover => (application & parts).HasFlag(cover));

    /// <summary>At most one for each application: with two, nobody would know which one the person meant.</summary>
    internal static bool IsClear(SunshineParts parts) =>
        ((SunshineParts[])[OfPlaynite, OfRescue]).All(application => (application & parts) == ChosenIn(application, parts));

    /// <summary>Where the file of a cover is, inside the folder of the Trigger and of the gate.</summary>
    public static string PathOf(string folder, SunshineParts cover) => $@"{(folder ?? throw new ArgumentNullException(nameof(folder))).TrimEnd('\\', '/')}\{Folder}\{FileOf(cover)}";
}
