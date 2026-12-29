using System.Globalization;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.Application.Setup;

/// <summary>How the trial of the screen ended.</summary>
public enum ScreenTrialEnd
{
    /// <summary>The screen changed and went back. Whether the person saw it, only they can say.</summary>
    Back,

    /// <summary>At the refresh rate it runs now, the screen has no other size to try.</summary>
    NoOtherSize,

    /// <summary>Windows did not change it.</summary>
    Refused,

    /// <summary>It changed, and Windows did not put it back. The app tries again when it opens.</summary>
    NotBack,

    /// <summary>There is a stream, or one began meanwhile: the screen is the stream's.</summary>
    StreamOn,
}

/// <summary>
/// The "Check" step of the assistant (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5): the main screen goes to another size
/// for a moment and comes back, the way a stream does it. What it was is on the disk before it changes (P2), in a file of its own, so nothing
/// takes the trial for a stream; and a stream that begins puts the screen back before anything else.
/// </summary>
/// <param name="screen">Changes the main screen, and nothing else.</param>
/// <param name="inTurn">Runs something with no stream beginning or ending next to it.</param>
/// <param name="current">The size of the main screen; null when it cannot be read.</param>
/// <param name="sizes">Every size it accepts at its refresh rate; empty when they cannot be read.</param>
/// <param name="streamOn">Whether there is a stream, or something of one.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="log">Where how it went is written.</param>
public sealed class ScreenTrial(
    SessionOrchestrator screen,
    Func<Func<CancellationToken, Task>, CancellationToken, Task> inTurn,
    Func<Resolution?> current,
    Func<IReadOnlyList<Resolution>> sizes,
    Func<bool> streamOn,
    TimeProvider timeProvider,
    IDiagnosticLog log)
{
    /// <summary>How long the screen stays changed.</summary>
    public const int Seconds = 10;

    /// <summary>The first one every screen has, and small enough for the change to be seen. The others are for who already uses it.</summary>
    private static readonly Resolution[] _candidates = [new(1280, 720), new(1920, 1080), new(1600, 900)];

    private readonly Lock _gate = new();
    private CancellationTokenSource? _countdown;
    private Task _last = Task.CompletedTask;

    /// <summary>The size it would try; null when there is none.</summary>
    public Resolution? Choose()
    {
        if (current() is not { } now)
        {
            return null;
        }

        var accepted = sizes();
        return _candidates.FirstOrDefault(size => size != now && (accepted.Count == 0 || accepted.Contains(size)));
    }

    /// <summary>Changes the screen, counts and puts it back.</summary>
    /// <param name="secondsLeft">Told each second, while the screen is changed.</param>
    /// <param name="cancellationToken">Of the app: the screen goes back all the same.</param>
    public Task<ScreenTrialEnd> RunAsync(Action<int> secondsLeft, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(secondsLeft);
        var run = TryAsync(secondsLeft, cancellationToken);
        _last = run;
        return run;
    }

    /// <summary>The screen goes back now, never on the thread that asks: changing it takes a moment.</summary>
    public Task StopAsync()
    {
        lock (_gate)
        {
            return _countdown?.CancelAsync() ?? Task.CompletedTask;
        }
    }

    /// <summary>A stream is about to begin, and has the turn: what it writes down has to be the screen of the person.</summary>
    public async Task GiveWayAsync(CancellationToken cancellationToken)
    {
        if (screen.HasSessionOnDisk)
        {
            await PutBackAsync(cancellationToken).ConfigureAwait(false);
            await StopAsync().ConfigureAwait(false);
        }
    }

    /// <summary>The app is closing: waits for the screen to be back.</summary>
    public async Task FinishAsync()
    {
        await StopAsync().ConfigureAwait(false);
        await _last.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task<ScreenTrialEnd> TryAsync(Action<int> secondsLeft, CancellationToken cancellationToken)
    {
        if (Choose() is not { } size)
        {
            Log(DiagnosticLevel.Info, "the main screen has no other size to try");
            return ScreenTrialEnd.NoOtherSize;
        }

        using var countdown = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_gate)
        {
            _countdown = countdown;
        }

        try
        {
            var end = ScreenTrialEnd.StreamOn;
            await inTurn(async token => end = streamOn() ? ScreenTrialEnd.StreamOn : await ChangeAsync(size, token).ConfigureAwait(false), cancellationToken)
                .ConfigureAwait(false);
            if (end != ScreenTrialEnd.Back)
            {
                return end;
            }

            await CountAsync(secondsLeft, countdown.Token).ConfigureAwait(false);

            // A stream that began meanwhile has already put it back.
            await inTurn(async token => end = await PutBackAsync(token).ConfigureAwait(false), CancellationToken.None).ConfigureAwait(false);
            return end == ScreenTrialEnd.Back && streamOn() ? ScreenTrialEnd.StreamOn : end;
        }
        finally
        {
            lock (_gate)
            {
                _countdown = null;
            }
        }
    }

    private async Task CountAsync(Action<int> secondsLeft, CancellationToken cancellationToken)
    {
        try
        {
            for (int left = Seconds; left > 0; left--)
            {
                secondsLeft(left);
                await Task.Delay(TimeSpan.FromSeconds(1), timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // The person, a stream or the end of the app: it goes back now.
        }
    }

    /// <summary><see cref="ScreenTrialEnd.Back"/> means that it changed, and that there is something to put back.</summary>
    private async Task<ScreenTrialEnd> ChangeAsync(Resolution size, CancellationToken cancellationToken)
    {
        var trial = new ClientProfile
        {
            Id = "screen-trial",
            Name = "screen-trial",
            Display = new DisplayProfileSettings
            {
                Resolution = new ProfileValue<Resolution> { Mode = ProfileValueMode.Fixed, FixedValue = size },
                Hdr = new ProfileValue<bool> { Mode = ProfileValueMode.Leave },
                FpsLimit = new ProfileValue<int> { Mode = ProfileValueMode.Leave },
            },
        };
        var applied = await screen.ApplyAsync(trial, new ClientRequest(), cancellationToken).ConfigureAwait(false);
        if (applied is { Status: SessionApplyStatus.Applied, Problems.Count: 0 })
        {
            Log(DiagnosticLevel.Info, string.Create(CultureInfo.InvariantCulture, $"the main screen went to {size.Width}x{size.Height} for {Seconds} s"));
            return ScreenTrialEnd.Back;
        }

        Log(DiagnosticLevel.Warning, "the main screen did not change: " + (applied.ErrorMessage ?? string.Join(" ", applied.Problems)));
        return await PutBackAsync(CancellationToken.None).ConfigureAwait(false) == ScreenTrialEnd.NotBack ? ScreenTrialEnd.NotBack : ScreenTrialEnd.Refused;
    }

    private async Task<ScreenTrialEnd> PutBackAsync(CancellationToken cancellationToken)
    {
        var restored = await screen.RestoreAsync(cancellationToken).ConfigureAwait(false);
        if (restored.Status is RestoreStatus.Failed or RestoreStatus.Incomplete)
        {
            Log(DiagnosticLevel.Error, "the main screen did not go back: " + string.Join(" ", restored.Problems));
            return ScreenTrialEnd.NotBack;
        }

        if (restored.Status == RestoreStatus.Restored)
        {
            Log(DiagnosticLevel.Info, "the main screen is back");
        }

        return ScreenTrialEnd.Back;
    }

    private void Log(DiagnosticLevel level, string message) => log.Write(level, "setup", DiagnosticEvents.Setup, message);
}
