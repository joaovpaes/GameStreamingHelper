using GameStreamingHelper.Application.DesktopWindows;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.Application.CloseGame;

/// <summary>X or Y on the game, on the Windows tab of the overlay (addendum 10 of docs/adr/0021-tela-janelas-do-overlay.md).</summary>
public sealed partial class CloseGameService
{
    /// <summary>
    /// One round for the window the person chose by name. <paramref name="act"/> asks it to close or ends it, with the rules of that
    /// tab checked again (<see cref="WindowActionService"/>); from there on it is the round of "Close the game": the curtain, the
    /// wait, the way back to the launcher. It never ends a game that was only asked, except with
    /// <see cref="CloseGameSettings.ForceWithoutConfirm"/>; one that stays waits for <see cref="HandleOverlayAsync"/>, which is what
    /// the alert tells the person to choose.
    /// </summary>
    /// <param name="game">The program of the window.</param>
    /// <param name="elevated">It runs as administrator.</param>
    /// <param name="act">What the button asks for; not called when another round is under way.</param>
    /// <param name="cancellationToken">Stops the wait and leaves the game as it is.</param>
    public async Task<CloseGameOutcome> HandleWindowAsync(ProcessIdentity game, bool elevated, Func<Task<WindowActionOutcome>> act, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(act);

        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CloseIgnored, "windows tab: still waiting for the previous game to close");
            return new CloseGameOutcome(CloseGameResult.Busy);
        }

        try
        {
            _confirmation.BeginRound();
            var target = new Target(game, elevated);
            return await AnnounceAsync(target, () => ActOnWindowAsync(target, act, cancellationToken)).ConfigureAwait(false);
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private async Task<CloseGameOutcome> ActOnWindowAsync(Target target, Func<Task<WindowActionOutcome>> act, CancellationToken cancellationToken)
    {
        WindowActionOutcome done = await act().ConfigureAwait(false);
        string name = target.Process.Name;
        return done.Status switch
        {
            // The window may go before the program does: gone or only asked, the wait tells.
            WindowActionStatus.Requested or WindowActionStatus.Gone => await WaitForWindowAsync(target, cancellationToken).ConfigureAwait(false),
            WindowActionStatus.Ended => Finish(CloseGameResult.Forced, target.Process, _settings.Current, "ended '" + name + "' from the windows tab"),
            WindowActionStatus.Blocked => new CloseGameOutcome(done.Block == WindowActionBlock.NoSession ? CloseGameResult.NoSession : CloseGameResult.Protected, name),
            WindowActionStatus.NotAllowed or WindowActionStatus.Refused => new CloseGameOutcome(CloseGameResult.AccessDenied, name),
            _ => new CloseGameOutcome(CloseGameResult.ForceFailed, name),
        };
    }

    /// <summary>The rest of the round of a game that may be ended. X also works on one that was open before the stream, and that one
    /// is never ended here (ADR 0016): it is only waited for.</summary>
    private async Task<CloseGameOutcome> WaitForWindowAsync(Target target, CancellationToken cancellationToken)
    {
        AppSettings settings = _settings.Current;
        ProcessIdentity process = target.Process;
        SessionStatus status = await _session.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (status.Kind != SessionStatusKind.Active || status.Since is not { } sessionStartedAt)
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CloseIgnored, "windows tab: the stream ended meanwhile; nobody waits for '" + process.Name + "'");
            return new CloseGameOutcome(CloseGameResult.NoSession, process.Name);
        }

        CloseGameProtectionReason reason = CloseGameProtection.Check(process, sessionStartedAt, settings);
        if (reason == CloseGameProtectionReason.None)
        {
            return await WaitAfterRequestAsync(target, settings, "windows tab: asked '" + process.Name + "' to close", cancellationToken).ConfigureAwait(false);
        }

        if (await WaitForExitAsync(target, TimeSpan.FromMilliseconds(settings.Controller.CloseGame.PoliteTimeoutMs), cancellationToken).ConfigureAwait(false))
        {
            return Finish(CloseGameResult.Closed, process, settings, "'" + process.Name + "' closed");
        }

        _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CloseProtected, "windows tab: '" + process.Name + "' did not close and is protected (" + Describe(reason) + "); it is left as it is");
        return new CloseGameOutcome(CloseGameResult.Protected, process.Name, reason);
    }
}
