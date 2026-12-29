using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Components;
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

/// <summary>What the window of the assistant shows.</summary>
/// <param name="Step">Where the person is.</param>
/// <param name="Items">What was found; null before the first look.</param>
/// <param name="Plan">What is proposed; null before the first look.</param>
/// <param name="Choice">What the person left chosen.</param>
/// <param name="IsLooking">The PC is being read.</param>
/// <param name="IsWaiting">There is a stream: the PC is not read, and nothing goes on.</param>
/// <param name="Lines">What "Apply" does, and how far each thing went; null before it.</param>
/// <param name="IsApplying">It is being done.</param>
public sealed record SetupState(
    SetupStep Step = SetupStep.Detect,
    IReadOnlyList<HealthItem>? Items = null,
    SetupPlan? Plan = null,
    SetupChoice? Choice = null,
    bool IsLooking = false,
    bool IsWaiting = false,
    IReadOnlyList<SetupLine>? Lines = null,
    bool IsApplying = false)
{
    /// <summary>What "Apply" would do; null before the first look.</summary>
    public SetupWork? Work => Plan?.Of(Choice ?? new SetupChoice());

    public bool CanGoOn => Plan is not null && !IsLooking && !IsWaiting && Step < SetupStep.Propose;

    /// <summary>There is something chosen, and the person has seen it.</summary>
    public bool CanApply => Step == SetupStep.Propose && !IsLooking && !IsWaiting && Work is { Count: > 0 };

    /// <summary>"Apply" ended, well or not.</summary>
    public bool IsApplied => Step == SetupStep.Apply && !IsApplying;

    /// <summary>Something of it is still to be done: going back proposes only that.</summary>
    public bool HasLeft => IsApplied && Lines?.Any(line => line.Status != SetupLineStatus.Done) == true;

    public bool CanGoBack => Step is SetupStep.Components or SetupStep.Propose || HasLeft;
}

/// <summary>
/// The assistant that sets the PC up (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5). Until "Apply" it only reads.
/// </summary>
/// <param name="health">Checks the PC.</param>
/// <param name="components">Where the programs stand.</param>
/// <param name="sunshine">What would change in Sunshine.</param>
/// <param name="startsWithWindows">Whether the app opens with Windows; null when it cannot be read.</param>
/// <param name="runner">Does what was chosen.</param>
/// <param name="timeProvider">The clock.</param>
public sealed class SetupAssistant(
    HealthService health,
    ComponentService components,
    SunshineSetupService sunshine,
    Func<bool?> startsWithWindows,
    SetupRunner runner,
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
    public void Begin() => Publish(state => state.IsApplying ? state : new SetupState { IsLooking = state.IsLooking });

    /// <summary>Reads the PC. Not on the thread of the screen. Asked again meanwhile, it does nothing.</summary>
    public async Task LookAsync(CancellationToken cancellationToken)
    {
        if (State.Step == SetupStep.Apply || Interlocked.Exchange(ref _looking, 1) != 0)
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
            (var expected, _seen) = sunshine.Foresee(withSunshine: IsMissing(programs, ComponentId.Sunshine), withViGEmBus: IsMissing(programs, ComponentId.ViGEmBus));
            var plan = SetupPlan.For(programs, items, expected, startsWithWindows());
            Publish(state => state with { Items = items, Plan = plan, IsWaiting = false });
        }
        finally
        {
            Volatile.Write(ref _looking, 0);
            Publish(state => state with { IsLooking = false });
        }
    }

    public void GoOn() => Publish(state => state.CanGoOn ? state with { Step = state.Step + 1 } : state);

    /// <summary>From "Apply", what was read is no longer true: the plan is null until <see cref="LookAsync"/>.</summary>
    public void GoBack() => Publish(state =>
        !state.CanGoBack ? state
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
