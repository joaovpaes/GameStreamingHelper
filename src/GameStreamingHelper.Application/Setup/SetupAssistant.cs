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
public sealed record SetupState(
    SetupStep Step = SetupStep.Detect,
    IReadOnlyList<HealthItem>? Items = null,
    SetupPlan? Plan = null,
    SetupChoice? Choice = null,
    bool IsLooking = false,
    bool IsWaiting = false)
{
    /// <summary>What "Apply" would do; null before the first look.</summary>
    public SetupWork? Work => Plan?.Of(Choice ?? new SetupChoice());

    public bool CanGoOn => Plan is not null && !IsLooking && !IsWaiting && Step < SetupStep.Propose;

    public bool CanGoBack => Step is SetupStep.Components or SetupStep.Propose;
}

/// <summary>
/// The assistant that sets the PC up (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5). Until "Apply" it only reads.
/// </summary>
/// <param name="health">Checks the PC.</param>
/// <param name="components">Where the programs stand.</param>
/// <param name="sunshine">What would change in Sunshine.</param>
/// <param name="startsWithWindows">Whether the app opens with Windows; null when it cannot be read.</param>
/// <param name="timeProvider">The clock.</param>
public sealed class SetupAssistant(
    HealthService health, ComponentService components, SunshineSetupService sunshine, Func<bool?> startsWithWindows, TimeProvider timeProvider)
{
    private static readonly TimeSpan _again = TimeSpan.FromMilliseconds(250);

    private readonly Lock _gate = new();
    private int _looking;

    /// <summary>Raised on any thread, after <see cref="State"/> changed.</summary>
    public event Action? Changed;

    public SetupState State { get; private set; } = new();

    /// <summary>Reads the PC. Not on the thread of the screen. Asked again meanwhile, it does nothing.</summary>
    public async Task LookAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _looking, 1) != 0)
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
            var expected = sunshine.Foresee(withSunshine: IsMissing(programs, ComponentId.Sunshine), withViGEmBus: IsMissing(programs, ComponentId.ViGEmBus));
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

    public void GoBack() => Publish(state => state.CanGoBack ? state with { Step = state.Step - 1 } : state);

    public void Choose(Func<SetupChoice, SetupChoice> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Publish(state => state with { Choice = change(state.Choice ?? new SetupChoice()) });
    }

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
