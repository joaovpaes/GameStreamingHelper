using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.DesktopWindows;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain.Keyboard;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.Application.Overlay;

/// <summary>
/// What closes the overlay and only then does its work (ROADMAP REF2g): "Close the game", X and Y on the game in the Windows
/// tab, "End session" and the shortcuts. It begins on the overlay's thread, and what comes after the close runs with no overlay
/// on screen.
/// </summary>
internal sealed class OverlayLeaving
{
    private static readonly TimeSpan _shortcutDelay = TimeSpan.FromMilliseconds(250);

    private readonly IOverlayServices _host;
    private readonly IOverlayClock _clock;
    private readonly OverlayHostLog _log;
    private readonly OverlayPresenter _screen;
    private readonly OverlayInputGate _input;
    private readonly OverlayFocus _focus;
    private readonly Func<Task> _close;
    private readonly Func<string, Task> _closeBeforeTheGame;

    /// <param name="host">The app's services.</param>
    /// <param name="clock">The wait between the close and the keys of a shortcut.</param>
    /// <param name="log">Where an error nobody waits for goes.</param>
    /// <param name="screen">What the overlay shows.</param>
    /// <param name="input">The controller: the A that confirmed has to be up before the game runs.</param>
    /// <param name="focus">Told that nobody gets the focus back when the game is on its way out.</param>
    /// <param name="close">Closes the overlay; ends when it is closed.</param>
    /// <param name="closeBeforeTheGame">The same, with the game paused until the window is gone; it runs again before this ends,
    /// because a frozen program does not answer a request to close. Takes the reason, for the log.</param>
    public OverlayLeaving(
        IOverlayServices host,
        IOverlayClock clock,
        OverlayHostLog log,
        OverlayPresenter screen,
        OverlayInputGate input,
        OverlayFocus focus,
        Func<Task> close,
        Func<string, Task> closeBeforeTheGame)
    {
        _host = host;
        _clock = clock;
        _log = log;
        _screen = screen;
        _input = input;
        _focus = focus;
        _close = close;
        _closeBeforeTheGame = closeBeforeTheGame;
    }

    /// <summary>
    /// "Close the game" on the home screen (E19c-2, addendum 10 of
    /// docs/adr/0016-fechar-jogo-pelo-controle.md). After
    /// the question, A closes the overlay, lets the frozen game run (a frozen program does not answer a request
    /// to close) and asks the game Playnite points at to close, as clicking its X does. How it
    /// went is said by the alert of the close-game combo (screen 33), because the overlay is gone. Choosing
    /// it again while the game is still there ends that same process.
    /// </summary>
    public async Task CloseGameAsync()
    {
        CloseGameService? closeGame = _host.CloseGame;
        var targets = _host.GameTargets;
        if (closeGame is null || targets is null)
        {
            _screen.Say(OverlayNoteKind.Warn, "Overlay.CloseGame.Unavailable");
            _host.Log(DiagnosticLevel.Warning, "overlay", "close the game: the close-game service is not available; nothing was closed");
            _screen.Render();
            return;
        }

        await LeaveAndCloseAsync(closeGame, name: null, () => closeGame.HandleOverlayAsync(targets, CancellationToken.None));
    }

    /// <summary>
    /// X or Y on the game in the Windows tab, already confirmed there (addendum 10 of
    /// docs/adr/0021-tela-janelas-do-overlay.md): the same way out as <see cref="CloseGameAsync"/>, because the overlay would stay
    /// open over the picture of a game that is gone (D-JANELAS-FECHAR-JOGO). Only what is asked of the window is of that tab.
    /// </summary>
    /// <param name="closeGame">The service that follows the game until it is gone.</param>
    /// <param name="window">The window chosen.</param>
    /// <param name="game">Its program, the game.</param>
    /// <param name="end">Y: ends it instead of asking.</param>
    public Task CloseGameWindowAsync(CloseGameService closeGame, DesktopWindow window, ProcessIdentity game, bool end) =>
        LeaveAndCloseAsync(
            closeGame,
            _host.GameNames.Display(game.Name),
            () => closeGame.HandleWindowAsync(
                game,
                window.Elevated,
                () => end ? _host.WindowActions.EndAsync(window, CancellationToken.None) : _host.WindowActions.CloseAsync(window, CancellationToken.None),
                CancellationToken.None));

    /// <summary>Closes the overlay, runs <paramref name="round"/> with the game free again and says how it went.</summary>
    private async Task LeaveAndCloseAsync(CloseGameService closeGame, string? name, Func<Task<CloseGameOutcome>> round)
    {
        if (!await LeaveAsync("the game is closed from the overlay"))
        {
            return;
        }

        var alert = _host.CloseGameAlert;
        alert?.RoundStartedFromOverlay(name, covered: _host.Live.Current.HasCurtain);
        try
        {
            CloseGameOutcome outcome = await round();
            _host.Log(DiagnosticLevel.Info, "overlay", "close the game: " + outcome.Result);
            alert?.Completed(outcome with { ProcessName = outcome.ProcessName is null ? null : _host.GameNames.Display(outcome.ProcessName) });
            if (outcome.Result is CloseGameResult.Closed or CloseGameResult.Forced)
            {
                LauncherReturned();
            }

            if (outcome.Result == CloseGameResult.AwaitingConfirmation
                && await closeGame.WatchLateExitAsync(CancellationToken.None) is { } late)
            {
                alert?.ClosedLate(_host.GameNames.Display(late), covered: _host.Live.Current.Screens.HasFlag(LiveScreens.Curtain));
                LauncherReturned();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _host.Log(DiagnosticLevel.Warning, "overlay", "close the game failed: " + ex.Message);
            alert?.Reset();
        }
    }

    /// <summary>
    /// "End session" on the home screen (I43a, docs/adr/0068-encerrar-sessao-pelo-overlay.md). After the question, A
    /// closes the overlay, lets the frozen game and Playnite run and starts <see cref="EndSessionService"/>; when it
    /// stops halfway, the alert of the close-game combo says why.
    /// </summary>
    public async Task EndSessionAsync()
    {
        if (!await LeaveAsync("the session is ended from the overlay"))
        {
            return;
        }

        // A curtain covers it from start to end (I43b): the alert does not say it too. In the desktop mode there is none.
        var alert = _host.CloseGameAlert;
        alert?.EndSessionStarted(covered: _host.Live.Current.HasCurtain);
        try
        {
            EndSessionOutcome outcome = await _host.EndSessionAsync(CancellationToken.None);
            _host.Log(DiagnosticLevel.Info, "overlay", "end session: " + outcome.Result);
            alert?.EndSessionCompleted(outcome with { ProcessName = outcome.ProcessName is null ? null : _host.GameNames.Display(outcome.ProcessName) });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _host.Log(DiagnosticLevel.Warning, "overlay", "end session failed: " + ex.GetType().Name);
            alert?.EndSessionCompleted(new EndSessionOutcome(EndSessionResult.PlayniteStillOpen));
        }
    }

    /// <summary>Closes the overlay with the game paused until the window is gone; nobody gets the focus back.</summary>
    /// <param name="why">Why the game runs again, for the log.</param>
    /// <returns>False when the overlay closed meanwhile (the stream ended): nothing is left to do.</returns>
    private async Task<bool> LeaveAsync(string why)
    {
        _screen.Busy = true;

        // The A that confirmed is still down, and the game reads the controller too.
        await _input.WaitForReleaseAsync();

        bool open = _screen.Window is not null;
        _screen.Busy = false;
        if (open)
        {
            _focus.ForgetPrevious();
            await _closeBeforeTheGame(why);
        }

        return open;
    }

    /// <summary>Closes the overlay so the focus goes back to the game, waits a moment for Windows
    /// to finish moving it, and only then sends the keys (they go to whatever is in front).</summary>
    public async Task SendShortcutAsync(KeyShortcut shortcut)
    {
        string name = ShortcutNames.Of(shortcut, _screen.Text);
        await _close();
        await _clock.Delay(_shortcutDelay);

        // The keys of this app never reach a window that runs as administrator (Windows drops them
        // without an error), so for such a game "Close window" goes through the same path as the
        // close-game combo instead of claiming the keys were sent.
        if (string.Equals(shortcut.Id, "closeWindow", StringComparison.Ordinal)
            && _host.CloseGame is { } closeGame
            && await TryCloseElevatedAsync(closeGame, name))
        {
            return;
        }

        var order = KeyCatalog.ToPressOrder(shortcut.Keys);
        if (order is null)
        {
            _host.Log(DiagnosticLevel.Warning, "shortcut", "'" + name + "' not sent: it has a key that is not known");
            return;
        }

        int expected = order.Count * 2;
        int accepted = _host.KeyboardSender.Send(order);
        if (accepted >= expected)
        {
            _host.Log(DiagnosticLevel.Info, "shortcut", "sent '" + name + "' (" + shortcut.KeysText() + ")");
        }
        else
        {
            string acceptedText = accepted.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string expectedText = expected.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _host.Log(
                DiagnosticLevel.Warning,
                "shortcut",
                "'" + name + "' (" + shortcut.KeysText() + "): Windows accepted " + acceptedText + " of " + expectedText + " key events; a window running as administrator ignores keys from this app");
        }
    }

    private async Task<bool> TryCloseElevatedAsync(CloseGameService closeGame, string name)
    {
        try
        {
            return await closeGame.CloseElevatedWindowAsync(_host.GetGameForeground(), CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _host.Log(DiagnosticLevel.Warning, "shortcut", "'" + name + "' failed: " + ex.Message);
            return true;
        }
    }

    /// <summary>The launcher is back in front after the close: Playnite must not stay "not active" (D-PLAYNITE-PRESO-EM-EXECUCAO).
    /// Off the UI thread: finding its window reads the process list.</summary>
    private void LauncherReturned()
    {
        var quiet = _host.PlayniteQuiet;
        if (quiet is not null)
        {
            Task.Run(quiet.LauncherReturned).Observe(_log, "overlay", "launcher returned");
        }
    }
}
