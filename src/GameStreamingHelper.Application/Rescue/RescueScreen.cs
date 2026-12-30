using GameStreamingHelper.Application.Controller;

namespace GameStreamingHelper.Application.Rescue;

/// <summary>What the person can ask for once the PC is back.</summary>
public enum RescueAction
{
    /// <summary>The stream goes on with Playnite.</summary>
    OpenPlaynite,

    /// <summary>Closes the rescue mode and, with it, the stream that waits for it.</summary>
    Leave,
}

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

/// <summary>
/// What the screen of the rescue mode shows and does, without a window (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of
/// E13): the lines of <see cref="RescueRunner"/> and, when all of them are over, what the person can ask for. For one thread.
/// </summary>
/// <param name="isStreamWaiting">Whether the gate opened it: there is a stream, which can go on with Playnite.</param>
public sealed class RescueScreen(bool isStreamWaiting)
{
    private readonly RescueLine[] _lines = [.. RescueLine.All];
    private readonly RescueAction[] _actions = isStreamWaiting ? [RescueAction.OpenPlaynite, RescueAction.Leave] : [RescueAction.Leave];
    private int _selected;

    public bool IsStreamWaiting { get; } = isStreamWaiting;

    public IReadOnlyList<RescueLine> Lines => _lines;

    public bool IsWorking => !Array.TrueForAll(_lines, line => line.IsOver);

    public RescueHeading Heading =>
        IsWorking ? RescueHeading.Working
        : _lines[(int)RescueTask.TakeOver].Status == RescueStatus.Failed ? RescueHeading.NotBack
        : Array.Exists(_lines, line => line.Status == RescueStatus.Failed) ? RescueHeading.BackInPart
        : RescueHeading.Back;

    /// <summary>None while it works: leaving in the middle would end the stream, and the work would go on with no one looking.</summary>
    public IReadOnlyList<RescueAction> Actions => IsWorking ? [] : _actions;

    public RescueAction? Selected => IsWorking ? null : _actions[_selected];

    public void Show(RescueLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        _lines[(int)line.Task] = line;
    }

    /// <summary>One press of the controller or of the keyboard.</summary>
    /// <returns>What the person chose, if they did.</returns>
    public RescueAction? Press(NavInput input)
    {
        if (IsWorking)
        {
            return null;
        }

        switch (input)
        {
            case NavInput.Up:
                _selected = Math.Max(_selected - 1, 0);
                return null;
            case NavInput.Down:
                _selected = Math.Min(_selected + 1, _actions.Length - 1);
                return null;
            case NavInput.Confirm:
                return _actions[_selected];
            case NavInput.Back:
                return RescueAction.Leave;
            default:
                return null;
        }
    }
}
