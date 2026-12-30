using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.DesktopWindows;

namespace GameStreamingHelper.Application.Rescue;

/// <summary>What a button of the screen does.</summary>
public enum RescueAction
{
    /// <summary>The stream goes on with Playnite.</summary>
    OpenPlaynite,

    /// <summary>Goes to the programs that can be closed or, with only one, straight to the question about it.</summary>
    ClosePrograms,

    /// <summary>Asks about one program.</summary>
    ChooseProgram,

    /// <summary>Closes the program of the question.</summary>
    CloseProgram,

    /// <summary>Writes the diagnostic package (docs/adr/0038-pacote-de-diagnostico-v2.md).</summary>
    Report,

    /// <summary>Back to the first choices.</summary>
    Back,

    /// <summary>Closes the rescue mode and, with it, the stream that waits for it.</summary>
    Leave,
}

/// <summary>One button.</summary>
/// <param name="Action">What it does.</param>
/// <param name="Program">The program it is about, for <see cref="RescueAction.ChooseProgram"/> and <see cref="RescueAction.CloseProgram"/>.</param>
public sealed record RescueChoice(RescueAction Action, StuckProgram? Program = null);

/// <summary>The title of the screen, as the end of the UI string <c>Rescue.Title.&lt;Heading&gt;</c>.</summary>
public enum RescueHeading
{
    Working,
    Back,

    /// <summary>Something did not go right; its line says what.</summary>
    BackInPart,

    /// <summary>The stuck app did not go away, so nothing was touched.</summary>
    NotBack,
}

/// <summary>What the last choice is doing or did, as the end of the UI string <c>Rescue.News.&lt;Kind&gt;</c>.</summary>
public enum RescueNewsKind
{
    Closing,
    Closed,
    NotClosed,

    /// <summary>It runs as administrator, and the permission of the General screen is not there.</summary>
    NotAllowed,
    Reporting,
    Reported,
    NotReported,
}

/// <param name="Kind">What happened.</param>
/// <param name="Program">The name of the program it is about.</param>
public sealed record RescueNews(RescueNewsKind Kind, string? Program = null)
{
    /// <summary>Still going on.</summary>
    public bool IsBusy => Kind is RescueNewsKind.Closing or RescueNewsKind.Reporting;

    public bool IsGood => Kind is RescueNewsKind.Closed or RescueNewsKind.Reported;

    public static RescueNews OfClosing(WindowActionStatus status, string program) => new(
        status switch
        {
            WindowActionStatus.Ended or WindowActionStatus.Gone => RescueNewsKind.Closed,
            WindowActionStatus.NotAllowed => RescueNewsKind.NotAllowed,
            _ => RescueNewsKind.NotClosed,
        },
        program);
}

/// <summary>
/// What the screen of the rescue mode shows and does, without a window (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of
/// E13): the lines of <see cref="RescueRunner"/> and, when all of them are over, what the person can ask for. For one thread.
/// </summary>
/// <param name="isStreamWaiting">Whether the gate opened it: there is a stream, which can go on with Playnite.</param>
public sealed class RescueScreen(bool isStreamWaiting)
{
    /// <summary>As many as fit; the ones that do not answer come first.</summary>
    public const int MaxPrograms = 4;

    private readonly RescueLine[] _lines = [.. RescueLine.All];
    private IReadOnlyList<StuckProgram> _programs = [];
    private StuckProgram? _asked;
    private RescueChoice? _selected;

    public bool IsStreamWaiting { get; } = isStreamWaiting;

    public IReadOnlyList<RescueLine> Lines => _lines;

    public bool IsWorking => !Array.TrueForAll(_lines, line => line.IsOver);

    public RescueHeading Heading =>
        IsWorking ? RescueHeading.Working
        : _lines[(int)RescueTask.TakeOver].Status == RescueStatus.Failed ? RescueHeading.NotBack
        : Array.Exists(_lines, line => line.Status == RescueStatus.Failed) ? RescueHeading.BackInPart
        : RescueHeading.Back;

    /// <summary>What can be closed now, the most likely first.</summary>
    public IReadOnlyList<StuckProgram> Programs => _programs;

    /// <summary>The person is picking one of <see cref="Programs"/>.</summary>
    public bool IsChoosing { get; private set; }

    /// <summary>The program the person is asked about.</summary>
    public StuckProgram? Asked => _asked;

    public RescueNews? News { get; private set; }

    /// <summary>None while it works: leaving in the middle would end the stream, and the work would go on with no one looking.</summary>
    public IReadOnlyList<RescueChoice> Choices =>
        IsWorking ? []
        : _asked is { } asked ? [new(RescueAction.CloseProgram, asked), new(RescueAction.Back)]
        : IsChoosing ? [.. _programs.Select(program => new RescueChoice(RescueAction.ChooseProgram, program)), new(RescueAction.Back)]
        : FirstChoices();

    /// <summary>Follows its button when others come and go above it.</summary>
    public RescueChoice? Selected
    {
        get
        {
            var choices = Choices;
            return choices.Count == 0 ? null : choices[SelectedIn(choices)];
        }
    }

    public void Show(RescueLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        _lines[(int)line.Task] = line;
    }

    /// <returns>Whether something changed.</returns>
    public bool Show(IReadOnlyList<StuckProgram> programs)
    {
        ArgumentNullException.ThrowIfNull(programs);
        if (programs.Take(MaxPrograms).SequenceEqual(_programs))
        {
            return false;
        }

        _programs = [.. programs.Take(MaxPrograms)];
        if (IsChoosing && _asked is null && _programs.Count == 0)
        {
            GoBack();
        }

        return true;
    }

    public void Show(RescueNews news) => News = news;

    /// <summary>One press of the controller or of the keyboard.</summary>
    /// <returns>What the person asked of the app; null when the press only moved through the screen.</returns>
    public RescueChoice? Press(NavInput input)
    {
        var choices = Choices;
        if (choices.Count == 0)
        {
            return null;
        }

        int now = SelectedIn(choices);
        switch (input)
        {
            case NavInput.Up:
                _selected = choices[Math.Max(now - 1, 0)];
                return null;
            case NavInput.Down:
                _selected = choices[Math.Min(now + 1, choices.Count - 1)];
                return null;
            case NavInput.Confirm:
                return Choose(choices[now]);
            case NavInput.Back:
                return Choose(new RescueChoice(IsChoosing || _asked is not null ? RescueAction.Back : RescueAction.Leave));
            default:
                return null;
        }
    }

    /// <summary>One of <see cref="Choices"/>, by the button or by a click.</summary>
    /// <returns>Same as <see cref="Press"/>.</returns>
    public RescueChoice? Choose(RescueChoice choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        switch (choice.Action)
        {
            case RescueAction.ClosePrograms when _programs is [var only]:
                Ask(only);
                return null;
            case RescueAction.ClosePrograms:
                IsChoosing = _programs.Count > 0;
                _selected = null;
                return null;
            case RescueAction.ChooseProgram:
                Ask(choice.Program!);
                return null;
            case RescueAction.Back:
                GoBack();
                return null;
            case RescueAction.CloseProgram:
                GoBack();
                return IsBusy ? null : choice;
            case RescueAction.Report:
                return IsBusy ? null : choice;
            default:
                // Also while something is going on: no one stays held here.
                return choice;
        }
    }

    private bool IsBusy => News?.IsBusy == true;

    private RescueChoice[] FirstChoices()
    {
        List<RescueChoice> choices = [];
        if (IsStreamWaiting)
        {
            choices.Add(new(RescueAction.OpenPlaynite));
        }

        if (_programs.Count > 0)
        {
            choices.Add(new(RescueAction.ClosePrograms));
        }

        choices.Add(new(RescueAction.Report));
        choices.Add(new(RescueAction.Leave));
        return [.. choices];
    }

    private void Ask(StuckProgram program)
    {
        _asked = program;
        _selected = null;
    }

    private void GoBack()
    {
        _asked = null;
        IsChoosing = false;
        _selected = null;
    }

    /// <summary>By the program and not by its window, whose title may change at any moment. Until the person moves, it is what they most
    /// likely came for: going on with the stream or, with none, closing this.</summary>
    private int SelectedIn(IReadOnlyList<RescueChoice> choices)
    {
        for (int i = 0; i < choices.Count; i++)
        {
            if (_selected is not null && choices[i].Action == _selected.Action && choices[i].Program?.Window.Process == _selected.Program?.Window.Process)
            {
                return i;
            }
        }

        return choices[^1].Action == RescueAction.Leave && !IsStreamWaiting ? choices.Count - 1 : 0;
    }
}
