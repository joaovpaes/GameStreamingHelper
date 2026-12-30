using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Setup;

/// <summary>The steps of the assistant, in order. The UI string is <c>Assistant.Step.&lt;name&gt;</c>.</summary>
public enum SetupStep
{
    Detect,
    Components,
    Propose,
    Apply,
    Check,
}

/// <summary>Where the trial of the screen is, in the "Check" step. The UI strings are <c>Assistant.Trial.&lt;name&gt;</c> and <c>.Text</c>, whose
/// {0} and {1} are the size of the trial and {2} the seconds left.</summary>
public enum SetupTrial
{
    Ready,

    /// <summary>The screen is changed right now.</summary>
    On,

    /// <summary>It went back: did the person see it?</summary>
    Back,

    /// <summary>The person did not.</summary>
    NotSeen,

    NoOtherSize,
    Refused,
    NotBack,
    StreamOn,
}

/// <summary>What the main button of the window does.</summary>
public enum SetupNext
{
    GoOn,
    Apply,

    /// <summary>To the conclusion.</summary>
    Finish,

    /// <summary>It is all over: back to the main window.</summary>
    Leave,
}

/// <summary>What the window of the assistant shows.</summary>
/// <param name="Step">Where the person is.</param>
/// <param name="Items">What was found; null before the first look.</param>
/// <param name="Plan">What is proposed; null before the first look.</param>
/// <param name="Choice">What the person left chosen.</param>
/// <param name="IsLooking">The PC is being read.</param>
/// <param name="IsWaiting">There is a stream: the PC is not read, and nothing goes on.</param>
/// <param name="Lines">What "Apply" does, and how far each thing went; null before it.</param>
/// <param name="IsApplying">It is being done.</param>
/// <param name="TrialSize">What the main screen would go to; null when there is no other size.</param>
/// <param name="Trial">Where the trial of the screen is.</param>
/// <param name="SecondsLeft">Until the screen goes back.</param>
/// <param name="IsOver">The conclusion is on the screen.</param>
public sealed record SetupState(
    SetupStep Step = SetupStep.Detect,
    IReadOnlyList<HealthItem>? Items = null,
    SetupPlan? Plan = null,
    SetupChoice? Choice = null,
    bool IsLooking = false,
    bool IsWaiting = false,
    IReadOnlyList<SetupLine>? Lines = null,
    bool IsApplying = false,
    Resolution? TrialSize = null,
    SetupTrial Trial = SetupTrial.Ready,
    int SecondsLeft = 0,
    bool IsOver = false)
{
    /// <summary>What "Apply" would do; null before the first look.</summary>
    public SetupWork? Work => Plan?.Of(Choice ?? new SetupChoice());

    /// <summary>From "Propose" only when there is nothing chosen: then there is nothing to apply either.</summary>
    public bool CanGoOn => IsApplied
        || (Plan is not null && !IsLooking && !IsWaiting && (Step < SetupStep.Propose || (Step == SetupStep.Propose && !CanApply)));

    /// <summary>There is something chosen, and the person has seen it.</summary>
    public bool CanApply => Step == SetupStep.Propose && !IsLooking && !IsWaiting && Work is { Count: > 0 };

    /// <summary>"Apply" ended, well or not.</summary>
    public bool IsApplied => Step == SetupStep.Apply && !IsApplying;

    /// <summary>Something of it is still to be done: going back proposes only that.</summary>
    public bool HasLeft => IsApplied && Lines?.Any(line => line.Status != SetupLineStatus.Done) == true;

    public bool CanGoBack => Step is SetupStep.Components or SetupStep.Propose || HasLeft || (Step == SetupStep.Check && !IsTrying && !IsOver);

    /// <summary>The trial was seen, or could not be.</summary>
    public bool CanFinish => Step == SetupStep.Check && !IsOver && !IsLooking && Trial is not (SetupTrial.Ready or SetupTrial.On);

    /// <summary>The screen is changed right now.</summary>
    public bool IsTrying => Trial == SetupTrial.On;

    public SetupNext Next =>
        IsOver ? SetupNext.Leave : Step == SetupStep.Check ? SetupNext.Finish : CanApply ? SetupNext.Apply : SetupNext.GoOn;

    public bool CanDoNext => Next switch
    {
        SetupNext.GoOn => CanGoOn,
        SetupNext.Finish => CanFinish,
        _ => true,
    };

    /// <summary>What still needs the person, in the conclusion.</summary>
    public IReadOnlyList<HealthItem> Left => [.. (Items ?? []).Where(item => item.Level == HealthLevel.Attention)];

    /// <summary>The application of the rescue mode as Moonlight shows it, once Sunshine has it; null while it does not.</summary>
    public string? RescueName =>
        Plan?.Sunshine.Apps?.FirstOrDefault(app => app.Part == SunshineParts.Rescue) is { } app
        && (!app.IsNew || ((Choice ?? new SetupChoice()).Parts.HasFlag(SunshineParts.Rescue) && IsSunshineDone))
            ? app.Name
            : null;

    private bool IsSunshineDone => Lines?.Any(line => line is { Task: SetupLine.Sunshine, Status: SetupLineStatus.Done }) == true;

    /// <summary>Installed just now, so nobody created its user and password yet.</summary>
    public bool IsSunshineNew => Lines?.Any(line => line is { Task: "Install.Sunshine", Status: SetupLineStatus.Done }) == true;
}

/// <summary>
/// The assistant that sets the PC up (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5). Until "Apply" it only reads.
/// </summary>
/// <param name="health">Checks the PC.</param>
/// <param name="components">Where the programs stand.</param>
/// <param name="sunshine">What would change in Sunshine.</param>
/// <param name="startsWithWindows">Whether the app opens with Windows; null when it cannot be read.</param>
/// <param name="runner">Does what was chosen.</param>
/// <param name="trial">Changes the screen for a moment.</param>
/// <param name="timeProvider">The clock.</param>
public sealed class SetupAssistant(
    HealthService health,
    ComponentService components,
    SunshineSetupService sunshine,
    Func<bool?> startsWithWindows,
    SetupRunner runner,
    ScreenTrial trial,
    TimeProvider timeProvider)
{
    private static readonly TimeSpan _again = TimeSpan.FromMilliseconds(250);

    private readonly Lock _gate = new();
    private int _looking;

    /// <summary>The files of Sunshine the plan came from: the auxiliary changes these and no others.</summary>
    private SunshineFiles? _seen;

    /// <summary>Raised on any thread, after <see cref="State"/> changed.</summary>
    public event Action? Changed;

    public SetupState State { get; private set; } = new();

    /// <summary>From the first step, unless something is still being done: then the window shows it again.</summary>
    public void Begin() => Publish(state => state.IsApplying || state.IsTrying ? state : new SetupState { IsLooking = state.IsLooking });

    /// <summary>Reads the PC. Not on the thread of the screen. Asked again meanwhile, it does nothing.</summary>
    public async Task LookAsync(CancellationToken cancellationToken)
    {
        if (State.Step >= SetupStep.Apply || Interlocked.Exchange(ref _looking, 1) != 0)
        {
            return;
        }

        try
        {
            Publish(state => state with { IsLooking = true });
            await health.CheckAsync(cancellationToken).ConfigureAwait(false);
            if (health.State is not { IsWaiting: false, Items: { } items })
            {
                Publish(state => state with { IsWaiting = true });
                return;
            }

            var programs = await LookAtProgramsAsync(cancellationToken).ConfigureAwait(false);

            // What is missing will be here by the time Sunshine is changed.
            (var expected, _seen) = sunshine.Foresee(
                withSunshine: IsMissing(programs, ComponentId.Sunshine),
                withViGEmBus: IsMissing(programs, ComponentId.ViGEmBus),
                withPlaynite: IsMissing(programs, ComponentId.Playnite));
            var plan = SetupPlan.For(programs, items, expected, startsWithWindows());
            var size = trial.Choose();
            Publish(state => state with { Items = items, Plan = plan, IsWaiting = false, TrialSize = size });
        }
        finally
        {
            Volatile.Write(ref _looking, 0);
            Publish(state => state with { IsLooking = false });
        }
    }

    public void GoOn() => Publish(state => state.CanGoOn ? state with { Step = state.Step == SetupStep.Propose ? SetupStep.Check : state.Step + 1 } : state);

    /// <summary>From "Apply", what was read is no longer true: the plan is null until <see cref="LookAsync"/>.</summary>
    public void GoBack() => Publish(state =>
        !state.CanGoBack ? state
        : state.Step == SetupStep.Check ? state with { Step = state.Lines is null ? SetupStep.Propose : SetupStep.Apply, Trial = SetupTrial.Ready }
        : state.Step == SetupStep.Apply ? state with { Step = SetupStep.Propose, Plan = null, Lines = null }
        : state with { Step = state.Step - 1 });

    /// <summary>Does what is chosen. Closing the window does not stop it.</summary>
    public async Task ApplyAsync(CancellationToken cancellationToken)
    {
        SetupWork? work = null;
        Publish(state =>
        {
            work = state.CanApply ? state.Work : null;
            return work is null ? state : state with { Step = SetupStep.Apply, IsApplying = true, Lines = SetupLine.For(work) };
        });
        if (work is null)
        {
            return;
        }

        try
        {
            await runner.RunAsync(work, _seen, Change, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Publish(state => state with { IsApplying = false });
        }
    }

    /// <summary>Takes back the changes in Sunshine, only. The programs stay.</summary>
    public async Task UndoSunshineAsync(CancellationToken cancellationToken)
    {
        if (!State.IsApplied)
        {
            return;
        }

        Publish(state => state with { IsApplying = true });
        try
        {
            Change(line => line.Task == SetupLine.Sunshine ? line with { Status = SetupLineStatus.Working, Note = "SunshineSetup.Busy" } : line);
            await sunshine.UndoAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // Without an answer, its card was busy: nothing changed.
            string? note = sunshine.State?.Answer is { } answer ? "SunshineSetup.Answer." + answer : null;
            var status = sunshine.State?.Answer is SunshineAnswer.Undone or SunshineAnswer.UndoneInPart ? SetupLineStatus.Undone : SetupLineStatus.Done;
            Change(line => line.Task == SetupLine.Sunshine ? line with { Status = status, Note = note } : line);
            Publish(state => state with { IsApplying = false });
        }
    }

    /// <summary>There is a change of the app in Sunshine to take back.</summary>
    public bool CanUndoSunshine => State.IsApplied && sunshine.State?.CanUndo == true;

    /// <summary>The main screen changes for a moment. Closing the window does not leave it changed.</summary>
    public async Task TryScreenAsync(CancellationToken cancellationToken)
    {
        bool begins = false;
        Publish(state =>
        {
            begins = state is { Step: SetupStep.Check, IsTrying: false, IsOver: false, IsLooking: false };
            return begins ? state with { Trial = SetupTrial.On, SecondsLeft = ScreenTrial.Seconds } : state;
        });
        if (!begins)
        {
            return;
        }

        var end = SetupTrial.Refused;
        try
        {
            end = await trial.RunAsync(left => Publish(state => state with { SecondsLeft = left }), cancellationToken).ConfigureAwait(false) switch
            {
                ScreenTrialEnd.Back => SetupTrial.Back,
                ScreenTrialEnd.NoOtherSize => SetupTrial.NoOtherSize,
                ScreenTrialEnd.NotBack => SetupTrial.NotBack,
                ScreenTrialEnd.StreamOn => SetupTrial.StreamOn,
                _ => SetupTrial.Refused,
            };
        }
        finally
        {
            Publish(state => state with { Trial = end });
        }
    }

    /// <summary>The screen goes back now, and not at the end of the count.</summary>
    public Task StopTrialAsync() => trial.StopAsync();

    /// <summary>The person did not see the screen change.</summary>
    public void SayNotSeen() => Publish(state => state.Trial == SetupTrial.Back ? state with { Trial = SetupTrial.NotSeen } : state);

    /// <summary>To the conclusion, with the PC as it is now: the person saw the screen change, or did not want to try.</summary>
    public async Task FinishAsync(CancellationToken cancellationToken)
    {
        bool finishes = false;
        Publish(state =>
        {
            finishes = state is { Step: SetupStep.Check, IsTrying: false, IsOver: false, IsLooking: false };
            return finishes ? state with { IsLooking = true } : state;
        });
        if (!finishes)
        {
            return;
        }

        try
        {
            await health.CheckAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // With a stream on, what was read before it.
            Publish(state => state with { IsLooking = false, IsOver = true, Items = health.State.Items ?? state.Items });
        }
    }

    /// <summary>The conclusion follows the PC: the person may come back from doing what was left.</summary>
    public async Task LookAgainAsync(CancellationToken cancellationToken)
    {
        if (!State.IsOver || Interlocked.Exchange(ref _looking, 1) != 0)
        {
            return;
        }

        try
        {
            await health.CheckAsync(cancellationToken).ConfigureAwait(false);

            // The same is not said again: the screen would be drawn from the top.
            Publish(state => state.IsOver && health.State.Items is { } items && !items.SequenceEqual(state.Items ?? []) ? state with { Items = items } : state);
        }
        finally
        {
            Volatile.Write(ref _looking, 0);
        }
    }

    public void Choose(Func<SetupChoice, SetupChoice> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Publish(state => state with { Choice = change(state.Choice ?? new SetupChoice()) });
    }

    private void Change(Func<SetupLine, SetupLine> change) =>
        Publish(state => state.Lines is { } lines ? state with { Lines = [.. lines.Select(change)] } : state);

    private static bool IsMissing(IReadOnlyList<ComponentState> programs, ComponentId id) =>
        programs.Any(program => program.Id == id && program.Standing == ComponentStanding.Missing);

    /// <summary>The card of the General screen may be busy with them: waits its turn.</summary>
    private async Task<IReadOnlyList<ComponentState>> LookAtProgramsAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            components.Look();
            if (!components.IsBusy && components.All is { Count: > 0 } all)
            {
                return all;
            }

            await Task.Delay(_again, timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    private void Publish(Func<SetupState, SetupState> change)
    {
        lock (_gate)
        {
            var next = change(State);
            if (next == State)
            {
                return;
            }

            State = next;
        }

        Changed?.Invoke();
    }
}
