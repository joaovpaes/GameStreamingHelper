namespace GameStreamingHelper.Protocol;

/// <summary>What the person can choose to have set up in Sunshine.</summary>
[Flags]
public enum SunshineParts
{
    None = 0,

    /// <summary>Its options that change the screen: the app does that itself (ADR 0026).</summary>
    Screen = 1,

    /// <summary>The commands that run the Trigger and the gate.</summary>
    Commands = 2,

    /// <summary>What is recommended for the video of an AMD card (S-VALOR-AMD). Only asked for when Sunshine uses one.</summary>
    Video = 4,

    /// <summary>The controller Sunshine creates: the overlay only reads one kind of it (ADR 0042). Only asked for with its driver on the PC.</summary>
    Controller = 8,

    /// <summary>How much Sunshine writes in its log: the app reads there how a session ends (ADR 0004).</summary>
    Log = 16,

    /// <summary>The application that opens Playnite: made when there is none, and put through the gate (E22). Only asked for with Playnite on
    /// the PC.</summary>
    App = 32,

    /// <summary>The application that opens the rescue mode (E13). Only asked for with its switch on.</summary>
    Rescue = 64,

    /// <summary>From here on, the picture Moonlight shows for an application, at most one for each (E13g): <see cref="SunshineCovers"/>.</summary>
    PlayniteBrand = 128,
    PlayniteGreen = 256,
    PlayniteScreen = 512,

    /// <summary>A picture of the person. There are two places for it: only one with another path is new to Sunshine, and so to Moonlight.</summary>
    PlayniteOwn = 1024,
    PlayniteOwnOther = 2048,

    RescueBrand = 4096,
    RescueGreen = 8192,
    RescueScreen = 16384,

    /// <summary>Everything the app may need or recommend. No picture is: only the person knows which one.</summary>
    All = Screen | Commands | Video | Controller | Log | App | Rescue,
}

/// <summary>What is changed.</summary>
public enum SunshineChangeKind
{
    /// <summary>An option of <c>sunshine.conf</c>.</summary>
    Option,

    /// <summary>One of the Command Preparations: Do and Undo.</summary>
    Preparation,

    /// <summary>The command of an application.</summary>
    Command,

    /// <summary>An application that was not there. After is its command.</summary>
    Application,

    /// <summary>The picture of an application that was there.</summary>
    Cover,
}

/// <summary>One change in the configuration of Sunshine: enough to show it to the person, and to undo it later.</summary>
/// <param name="Kind">What is changed.</param>
/// <param name="Name">The option, or the application it belongs to; null for the preparations of all applications.</param>
/// <param name="Before">How it was: the value, the command, or Do; null when it was not there.</param>
/// <param name="After">How it is after.</param>
/// <param name="UndoBefore">For a preparation, how Undo was.</param>
/// <param name="UndoAfter">For a preparation, how Undo is after.</param>
/// <param name="WasElevated">For a preparation, whether it ran as administrator. After the change it never does, not even undone: any program
/// of the person can change the file it runs (ADR 0028, section 2).</param>
/// <param name="IsOfNewApp">For a preparation, whether it came with an application the app made: the person chooses both together.</param>
public sealed record SunshineChange(
    SunshineChangeKind Kind,
    string? Name,
    string? Before,
    string? After,
    string? UndoBefore = null,
    string? UndoAfter = null,
    bool WasElevated = false,
    bool IsOfNewApp = false)
{
    /// <summary>A preparation that was not there.</summary>
    public bool IsNew => Kind == SunshineChangeKind.Preparation && Before is null && UndoBefore is null;
}

/// <summary>The two files of Sunshine after some changes, and the changes.</summary>
/// <param name="Conf">The text of <c>sunshine.conf</c>.</param>
/// <param name="Apps">The text of <c>apps.json</c>; null when there is none to change.</param>
/// <param name="Changes">What is different; empty when everything is as it should.</param>
public sealed record SunshinePlan(string Conf, string? Apps, IReadOnlyList<SunshineChange> Changes);
