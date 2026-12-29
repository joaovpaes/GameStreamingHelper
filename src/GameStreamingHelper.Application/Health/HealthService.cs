using GameStreamingHelper.Application.Diagnostics;

namespace GameStreamingHelper.Application.Health;

/// <summary>What the Health screen shows.</summary>
/// <param name="Items">The lines; null before the first check.</param>
/// <param name="IsWaiting">A stream is on, and the last check was left for later.</param>
/// <param name="Fixing">The line whose button was clicked, while it works.</param>
/// <param name="Answered">The line <paramref name="Answer"/> is about.</param>
/// <param name="Answer">How the last click ended.</param>
public sealed record HealthState(
    IReadOnlyList<HealthItem>? Items = null,
    bool IsWaiting = false,
    HealthSubject? Fixing = null,
    HealthSubject? Answered = null,
    HealthAnswer Answer = HealthAnswer.None)
{
    /// <summary>The lines that ask for attention, for the number on the menu.</summary>
    public IReadOnlyList<HealthItem> Attention => [.. (Items ?? []).Where(item => item.Level == HealthLevel.Attention)];
}

/// <summary>
/// Checks the PC and does what the buttons say, one thing at a time and never during a stream (P1, P13;
/// docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5). A check only reads.
/// </summary>
/// <param name="read">Reads the PC (<see cref="HealthReader"/>).</param>
/// <param name="fix">Does what a line says (<see cref="HealthFixes"/>).</param>
/// <param name="streamOn">Whether there is a stream, or something of one.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="log">The log.</param>
public sealed class HealthService(
    Func<CancellationToken, Task<IReadOnlyList<HealthItem>>> read,
    Func<HealthItem, CancellationToken, Task<HealthAnswer>> fix,
    Func<bool> streamOn,
    TimeProvider timeProvider,
    IDiagnosticLog log) : IDisposable
{
    /// <summary>How long after a stream the PC is looked at: by then it went back to what it was.</summary>
    public static readonly TimeSpan AfterStream = TimeSpan.FromSeconds(10);

    private const int TriesAfterStream = 6;

    private readonly SemaphoreSlim _oneCheck = new(1, 1);
    private readonly Lock _gate = new();
    private int _fixing;

    /// <summary>Raised on any thread, after <see cref="State"/> changed.</summary>
    public event Action? Changed;

    public HealthState State { get; private set; } = new();

    /// <summary>Not on the thread of the screen: it reads files, the registry and the Task Scheduler.</summary>
    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        await _oneCheck.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (streamOn())
            {
                Publish(state => state with { IsWaiting = true });
                return;
            }

            var items = await read(cancellationToken).ConfigureAwait(false);
            Publish(state => state with { Items = items, IsWaiting = false });
        }
        finally
        {
            _oneCheck.Release();
        }
    }

    /// <summary>The stream just ended: leaves the PC alone for a moment, and gives up if another one began.</summary>
    public async Task CheckAfterStreamAsync(CancellationToken cancellationToken)
    {
        for (int i = 0; i < TriesAfterStream; i++)
        {
            await Task.Delay(AfterStream, timeProvider, cancellationToken).ConfigureAwait(false);
            await CheckAsync(cancellationToken).ConfigureAwait(false);
            if (!State.IsWaiting)
            {
                return;
            }
        }
    }

    /// <summary>What the button of a line does, and another check to see how it is now. A click meanwhile is ignored.</summary>
    public async Task FixAsync(HealthItem item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Interlocked.Exchange(ref _fixing, 1) != 0)
        {
            return;
        }

        try
        {
            var answer = HealthAnswer.StreamOn;
            if (!streamOn())
            {
                Publish(state => state with { Fixing = item.Subject, Answered = null, Answer = HealthAnswer.None });
                answer = await RunAsync(item, cancellationToken).ConfigureAwait(false);
                await CheckAsync(cancellationToken).ConfigureAwait(false);
            }

            Publish(state => state with { Fixing = null, Answered = item.Subject, Answer = answer });
        }
        finally
        {
            Volatile.Write(ref _fixing, 0);
            Publish(state => state with { Fixing = null });
        }
    }

    public void Dispose() => _oneCheck.Dispose();

    private async Task<HealthAnswer> RunAsync(HealthItem item, CancellationToken cancellationToken)
    {
        try
        {
            var answer = await fix(item, cancellationToken).ConfigureAwait(false);
            log.Write(DiagnosticLevel.Info, "health", DiagnosticEvents.HealthFix, $"{item.Finding}: {item.Fix} ended ({answer})");
            return answer;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Any kind: the person has to be able to try again. No message: it can carry a folder of the person (P11).
            log.Write(DiagnosticLevel.Warning, "health", DiagnosticEvents.HealthFix, $"{item.Finding}: {item.Fix} failed: {ex.GetType().Name}");
            return HealthAnswer.Failed;
        }
    }

    private void Publish(Func<HealthState, HealthState> change)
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
