using GameStreamingHelper.Application.Components;

namespace GameStreamingHelper.Application.Setup;

/// <summary>How far one line of the "Apply" step went.</summary>
public enum SetupLineStatus
{
    Waiting,
    Working,
    Done,
    Failed,

    /// <summary>What it needs is one of the lines that failed.</summary>
    Skipped,

    /// <summary>Done, and taken back by the person.</summary>
    Undone,
}

/// <summary>One thing "Apply" does.</summary>
/// <param name="Task">Which one, with the UI string <c>Assistant.Task.&lt;Task&gt;</c>.</param>
/// <param name="Status">How far it went.</param>
/// <param name="Note">The UI string of what there is to say, whose {0} is the version on the PC, {1} the approved one and {2} the percentage;
/// null when there is nothing.</param>
/// <param name="Program">Where the program stands; null for everything else.</param>
public sealed record SetupLine(string Task, SetupLineStatus Status = SetupLineStatus.Waiting, string? Note = null, ComponentState? Program = null)
{
    /// <summary>The changes in Sunshine, all of them in one line.</summary>
    public const string Sunshine = "Sunshine";

    /// <summary>It will not go any further.</summary>
    public bool IsOver => Status is not (SetupLineStatus.Waiting or SetupLineStatus.Working);

    /// <summary>Of each program, half is the download.</summary>
    public int Percent => this switch
    {
        { IsOver: true } => 100,
        { Program: { Step: ComponentStep.Downloading } program } => program.Percent / 2,
        { Program.Step: ComponentStep.Downloaded } or { Status: SetupLineStatus.Working } => 50,
        _ => 0,
    };

    /// <summary>In the order they are done, which is the one of the screen.</summary>
    public static IReadOnlyList<SetupLine> For(SetupWork work)
    {
        ArgumentNullException.ThrowIfNull(work);
        List<SetupLine> lines = [.. work.Pieces.Where(piece => piece.Program is not null).Select(piece => new SetupLine(piece.Work + "." + piece.Id, Program: piece.Program))];
        if (work.Sunshine.Count > 0)
        {
            lines.Add(new SetupLine(Sunshine));
        }

        lines.AddRange(work.Pieces.Where(piece => piece.Program is null).Select(piece => new SetupLine(piece.Work + "." + piece.Id)));
        lines.AddRange(work.Settings.Select(setting => new SetupLine(setting.ToString())));
        return lines;
    }

    /// <summary>The whole step, from 0 to 100.</summary>
    public static int PercentOf(IReadOnlyList<SetupLine> lines) => lines.Count == 0 ? 100 : lines.Sum(line => line.Percent) / lines.Count;

    /// <summary>This line, now that its program stands here.</summary>
    /// <param name="program">Where it stands.</param>
    /// <param name="isOver">The installation ended, whatever it did.</param>
    internal SetupLine With(ComponentState program, bool isOver)
    {
        var status =
            program.Problem != ComponentProblem.None ? SetupLineStatus.Failed
            : !program.CanInstall ? SetupLineStatus.Done
            : isOver ? SetupLineStatus.Failed
            : program.Step is ComponentStep.Downloading or ComponentStep.Installing ? SetupLineStatus.Working
            : SetupLineStatus.Waiting;
        string? sentence = ComponentRow.For(program, busy: true).Sentence;
        bool saysNothing = status == SetupLineStatus.Waiting || (sentence is null && status != SetupLineStatus.Failed);
        return this with { Program = program, Status = status, Note = saysNothing ? null : "Component.Row." + (sentence ?? nameof(ComponentProblem.NotInstalled)) };
    }
}
