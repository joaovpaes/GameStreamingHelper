using System.Globalization;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain.Launcher;

namespace GameStreamingHelper.Application.Playnite;

/// <summary>
/// Desktop Playnite at the real end of the stream (addendum 15 of docs/adr/0062-porteiro-da-transmissao-playnite-ja-aberto.md).
/// "Quit" in Moonlight may get here while fullscreen Playnite is still closing, and one look then left the PC without the
/// Playnite the person had open (D-MODO-JANELA-NAO-VOLTA-NO-SAIR): this one looks again until it closed.
/// </summary>
/// <remarks>
/// <see cref="StreamStarted"/> and <see cref="StreamEnded"/> are called in the channel's turn, and Playnite is only opened in a turn
/// of its own: a stream that begins always comes before or after, never in the middle, and stops the wait.
/// </remarks>
public sealed class PlayniteDesktopReturn(
    PlayniteDesktopModule module,
    TimeProvider time,
    Func<TimeSpan, CancellationToken, Task> delay,
    IDiagnosticLog log) : IDisposable
{
    private const string Area = "playnite";

    /// <summary>How long fullscreen Playnite has to close. In the logs it took less than 10 s.</summary>
    public static TimeSpan Limit { get; } = TimeSpan.FromSeconds(60);

    /// <summary>The time between two looks (ADR 0043: programs are not looked for more often than this).</summary>
    public static TimeSpan Reading { get; } = TimeSpan.FromSeconds(2);

    private CancellationTokenSource? _waiting;

    /// <summary>The last wait (completed when there is none); it never fails.</summary>
    public Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>A stream began: it keeps fullscreen Playnite, and its own end brings desktop Playnite back.</summary>
    public void StreamStarted()
    {
        if (!Running.IsCompleted)
        {
            Log(DiagnosticLevel.Info, "another stream began: desktop Playnite waits for its end");
        }

        StopWaiting();
    }

    /// <summary>The stream is over for good: opens desktop Playnite now or, with fullscreen Playnite still open, once it closed.</summary>
    /// <param name="inTurn">Runs work with no start or end of a stream next to it.</param>
    /// <param name="appLifetime">Cancelled when the app closes.</param>
    public void StreamEnded(Func<Func<CancellationToken, Task>, CancellationToken, Task> inTurn, CancellationToken appLifetime)
    {
        ArgumentNullException.ThrowIfNull(inTurn);

        StopWaiting();
        if (module.ReopenIfMarked().Decision != PlayniteReopenDecision.KeepForLater)
        {
            return;
        }

        _waiting = CancellationTokenSource.CreateLinkedTokenSource(appLifetime);
        Running = SafeFire.ObserveAsync(WaitAsync(inTurn, _waiting.Token), log, Area, "waiting for fullscreen Playnite to close");
    }

    public void Dispose() => StopWaiting();

    private void StopWaiting()
    {
        CancellationTokenSource? waiting = Interlocked.Exchange(ref _waiting, null);
        waiting?.Cancel();
        waiting?.Dispose();
    }

    private async Task WaitAsync(Func<Func<CancellationToken, Task>, CancellationToken, Task> inTurn, CancellationToken cancellationToken)
    {
        long started = time.GetTimestamp();
        Log(DiagnosticLevel.Info, "fullscreen Playnite is still closing: desktop Playnite waits for it");
        while (time.GetElapsedTime(started) < Limit)
        {
            await delay(Reading, cancellationToken).ConfigureAwait(false);
            if (module.FullscreenOpen)
            {
                continue;
            }

            bool settled = false;
            await inTurn(
                turn =>
                {
                    // The turn may still be handed over at the very moment a stream that began stopped the wait.
                    turn.ThrowIfCancellationRequested();
                    settled = module.ReopenIfMarked().Decision != PlayniteReopenDecision.KeepForLater;
                    return Task.CompletedTask;
                },
                cancellationToken).ConfigureAwait(false);
            if (settled)
            {
                int ms = (int)time.GetElapsedTime(started).TotalMilliseconds;
                Log(DiagnosticLevel.Info, string.Create(CultureInfo.InvariantCulture, $"fullscreen Playnite closed within {ms} ms of the end of the stream"));
                return;
            }
        }

        Log(DiagnosticLevel.Warning, "fullscreen Playnite did not close in time: desktop Playnite stays closed until the end of the next stream");
    }

    private void Log(DiagnosticLevel level, string message) => log.Write(level, Area, DiagnosticEvents.PlayniteDesktopReopen, message);
}
