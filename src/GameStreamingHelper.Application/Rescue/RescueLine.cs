using GameStreamingHelper.Application.Session;

namespace GameStreamingHelper.Application.Rescue;

/// <summary>What the rescue mode does by itself, in the order it does it.</summary>
public enum RescueTask
{
    /// <summary>Takes the place of the app that was open.</summary>
    TakeOver,

    /// <summary>Lets go of a game that stayed frozen.</summary>
    Frozen,

    /// <summary>Puts the screen, the frame limit and the rest back.</summary>
    Pc,

    Rtss,

    /// <summary>Opens the app again.</summary>
    App,
}

public enum RescueStatus
{
    Waiting,
    Working,
    Done,

    /// <summary>It was right already.</summary>
    NothingToDo,
    Failed,

    /// <summary>What it needs failed.</summary>
    Skipped,
}

/// <summary>One line of the rescue mode.</summary>
/// <param name="Task">Which one.</param>
/// <param name="Status">How far it went.</param>
/// <param name="Note">What was found, as the end of the UI string <c>Rescue.Note.&lt;Task&gt;.&lt;Note&gt;</c>; null while there is nothing to say.</param>
/// <param name="Notices">For <see cref="RescueTask.Pc"/>, what did not go back.</param>
public sealed record RescueLine(RescueTask Task, RescueStatus Status = RescueStatus.Waiting, string? Note = null, IReadOnlyList<UserNotice>? Notices = null)
{
    public static IReadOnlyList<RescueLine> All { get; } = [.. Enum.GetValues<RescueTask>().Select(task => new RescueLine(task))];

    /// <summary>It will not go any further.</summary>
    public bool IsOver => Status is not (RescueStatus.Waiting or RescueStatus.Working);
}
