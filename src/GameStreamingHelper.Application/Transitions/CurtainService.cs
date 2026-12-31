using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Launcher;
using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Domain.Transitions;

namespace GameStreamingHelper.Application.Transitions;

/// <summary>
/// Connects <see cref="CurtainRule"/> to what happens (E23c, docs/adr/0034-transicoes-sem-windows.md): the start and the
/// end of the stream, Playnite's notices, closing a game, and what is in front. It keeps the state of the curtain and does what
/// the rule says (<c>CurtainService.Step.cs</c>); each other subject has a piece of its own (ROADMAP REF10): <see cref="CurtainNotices"/>,
/// <see cref="CurtainForeground"/>, <see cref="CurtainWatches"/>, <see cref="CurtainPicture"/>, <see cref="CurtainQuestion"/>
/// and <see cref="CurtainWindowActions"/>. What it hears of the stream and of the game, the stores it sees and whether it is up
/// are noted in <see cref="LiveSessionOwner"/> and read from there (ADR 0069). Not thread-safe: the app calls it on the UI
/// thread.
/// </summary>
public sealed partial class CurtainService
{
    /// <summary>A notice older than this is from another moment (the app just started, or the file was touched).</summary>
    public static readonly TimeSpan NoticeMaxAge = TimeSpan.FromSeconds(10);

    /// <summary>How often the app reads the window in front while the curtain is up.</summary>
    public static readonly TimeSpan ReadInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>How long a game window that does not fill the screen must stay in front to count: several games open in
    /// a window for a moment before going full screen, with the desktop around it (seen on the tablet, E23c).</summary>
    public static readonly TimeSpan WindowedGameGrace = TimeSpan.FromSeconds(5);

    /// <summary>After Playnite says a game stopped, its "game running" screen is still fading out for a moment.</summary>
    public static readonly TimeSpan RunningScreenFade = TimeSpan.FromSeconds(1.5);

    /// <summary>How long a game that does not answer Windows has to come back before its window counts as gone. One held by the
    /// overlay comes back within 0.3 s (seen on the author's PC); one stuck on its way out never does, and must be covered.</summary>
    public static readonly TimeSpan FrozenGameGrace = TimeSpan.FromSeconds(3);

    /// <summary>How long the question about the game, or the way out, is on screen before a button answers it: one pressed for the
    /// game, still unseen behind the curtain, must not end it or cancel its start.</summary>
    public static readonly TimeSpan AnswerGrace = TimeSpan.FromSeconds(1);

    /// <summary>The area of the curtain's lines in the log.</summary>
    internal const string Area = "curtain";

    private readonly ICurtainSurface _surface;
    private readonly IProcessController _processes;
    private readonly PauseTargetResolver _targets;
    private readonly TimeProvider _time;
    private readonly IDiagnosticLog _log;
    private readonly IPlayniteGameReader _playniteGame;
    private readonly LiveSessionOwner _live;
    private readonly Func<bool>? _gateRunning;
    private readonly Func<ProcessIdentity?>? _heldGame;
    private readonly IGameWindowController _windows;
    private readonly ICurrentSettingsProvider _settings;
    private readonly CurtainNotices _notices;
    private readonly CurtainForeground _foreground;
    private readonly CurtainWatches _watches;
    private readonly CurtainPicture _picture;
    private readonly CurtainQuestion _question = new();
    private readonly CurtainWindowActions _actions;

    private CurtainState _state = CurtainState.Hidden;
    private LauncherGameReport? _report;

    public CurtainService(
        ICurtainSurface surface,
        IWindowCoverage coverage,
        ICurtainWindows actions,
        IGameWindowController windows,
        IProcessController processes,
        IGameProcessSearch search,
        PauseTargetResolver targets,
        ICurrentSettingsProvider settings,
        IPlayniteNoticeSource notices,
        ICurtainCovers covers,
        TimeProvider time,
        IDiagnosticLog log,
        IGameWindowWatch gameWatch,
        IPlayniteGameReader playniteGame,
        LauncherIdentifier launchers,
        LiveSessionOwner live,
        Func<bool>? gateRunning = null,
        SessionCursor? cursor = null,
        Func<ProcessIdentity?>? heldGame = null)
    {
        _surface = surface;
        _processes = processes;
        _targets = targets;
        _settings = settings;
        _time = time;
        _log = log;
        _playniteGame = playniteGame;
        _live = live;
        _gateRunning = gateRunning;
        _heldGame = heldGame;
        _windows = windows;
        _notices = new CurtainNotices(notices, time, live, log);
        _watches = new CurtainWatches(gameWatch, live, GameWindowGone, PlayniteWindowGone);
        _foreground = new CurtainForeground(windows, coverage, search, targets, launchers, settings, time, live, _watches, CurtainTimings.Default);
        _picture = new CurtainPicture(covers, live, log);
        _actions = new CurtainWindowActions(actions, processes, _foreground, live, cursor, log);
    }

    /// <summary>True while the curtain is up, or pulled back.</summary>
    public bool IsActive => _state.Phase != CurtainPhase.Hidden;

    /// <summary>True while the app must call <see cref="Tick"/>: the curtain is up, or a game that did not answer may come
    /// back.</summary>
    public bool NeedsTick => IsActive || _watches.GameSilentSince is not null;

    /// <summary>True while the curtain leads out of the stream: the app then keeps it above everything and hides the mouse
    /// pointer over it.</summary>
    public bool EndsSession => IsActive && CurtainRule.EndsSession(_state.Kind);

    /// <summary>True while the app must read the controller and call <see cref="Buttons"/>. Never with the overlay open: it is over
    /// the curtain, and its buttons are not for the question behind it (D-CORTINA-RESPONDE-NO-OVERLAY).</summary>
    public bool NeedsController => (_state.Phase == CurtainPhase.Attention || _state.Exit) && !_live.Current.Screens.HasFlag(LiveScreens.Overlay);

    private bool On => _live.Current.CurtainOn();

    private CurtainTimings Timings
    {
        get
        {
            FeatureSettings features = _settings.Current.Features;
            CurtainTimings timings = features.IsEnabled(FeatureCatalog.CurtainExitKey) ? CurtainTimings.WithExit : CurtainTimings.Default;
            return features.IsEnabled(FeatureCatalog.EndLeftoversKey) ? timings with { StreamStays = CurtainTimings.StreamStaysFor } : timings;
        }
    }

    private bool Streaming => _live.Current.Stream is not null;

    /// <summary>What the person chose about the game that does not leave (CE1). The curtain only asks: whoever closes games does
    /// it.</summary>
    public event Action<ProcessIdentity, GameAnswer>? GameAnswered;

    /// <summary>What the person chose about what keeps the stream open (CE3). Here too the curtain only asks.</summary>
    public event Action<GameAnswer>? HolderAnswered;

    /// <summary>The window of the game went without a request to close: the person left by its own menu, and the program may
    /// still be on its way out (CE1).</summary>
    public event Action<ProcessIdentity>? GameLeftAlone;

    /// <summary>A game is over and the stream goes on, with or without a curtain (D-TELA-VOLTA-APOS-JOGO). Can come twice for
    /// the same game: when the app closed it, and when Playnite says it stopped.</summary>
    public event Action? GameGone;

    /// <summary>What is held on the controllers while the curtain asks something.</summary>
    public void Buttons(GamepadButtons held)
    {
        if (!NeedsController)
        {
            _question.NotHeard();
            return;
        }

        GamepadButtons pressed = _question.Pressed(held, _time.GetUtcNow());
        if (_state.AboutGame == GameQuestion.HoldsStream)
        {
            AnswerAboutHolder(pressed);
        }
        else if (_state.AboutGame is not null)
        {
            AnswerAboutGame(pressed);
        }
        else if (pressed.HasFlag(GamepadButtons.A) && _state.Phase == CurtainPhase.Attention)
        {
            Do(CurtainRule.PressA(_state, _time.GetUtcNow()), "the person asked to see the launcher");
        }
        else if (pressed.HasFlag(GamepadButtons.B) && _state.Exit)
        {
            TakeExit();
        }
        else if (pressed.HasFlag(GamepadButtons.B))
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CurtainLauncher, "keeps waiting (B)");
            Do(CurtainRule.PressB(_state), "the person keeps waiting");
        }
    }

    public void StreamStarting(string device, ClientProfile profile, DesiredEnvironment desired)
    {
        _watches.StopWatchingGame();
        _watches.StopWatchingPlaynite();
        _live.StreamStarting(device, profile.Name, profile.Curtain.Show);
        _picture.StreamStarting(profile.Curtain, desired);
        if (!On)
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CurtainShown, "not shown: off for this profile");
            Do(CurtainRule.End(_state), "this profile has no curtain");
            return;
        }

        Open(CurtainKind.Connect);

        // Playnite said "starting" in the stream before the pause, and the end of that stream forgot it: closing the game
        // must still wait for its "game running" screen to go (D-CORTINA-FECHAR-APOS-RETOMADA).
        bool gameOpen = _playniteGame.GameIsOpen();
        _live.PlayniteAnswered(gameOpen);
        if (gameOpen)
        {
            _notices.Log("the stream starts with a game open in Playnite");
            if (_playniteGame.GameThatMayBeOpen() is { } game)
            {
                _live.GameStillOpen(game.Name, game.Source, game.InstallDirectory, game.CoverPath);
            }
        }
    }

    public void StreamApplied(bool ok)
    {
        if (!ok)
        {
            StreamEnded();
            return;
        }

        _live.ProfileApplied();
        if (IsActive && _state.Kind == CurtainKind.Connect)
        {
            _surface.Update(View());
        }
    }

    public void StreamEnded()
    {
        _watches.StopWatchingGame();
        _watches.StopWatchingPlaynite();
        _live.StreamEnded();
        LogLauncherReport();
        Do(CurtainRule.StreamEnded(_state, _time.GetUtcNow(), Timings), "the stream ended");
    }

    /// <summary>Ending the session reached <paramref name="stage"/>: the first one brings the curtain, the others only
    /// change its lines. One that left meanwhile (a question in front) does not come back.</summary>
    public void EndSessionStage(EndSessionStage stage)
    {
        if (!Streaming)
        {
            return;
        }

        // An ending that closed everything stays known while the stream goes on: an earlier stage is another one.
        bool first = _live.Current.Ending is not { } ending || stage < ending.Stage;
        _live.EndingReached(stage);
        if (first)
        {
            _watches.StopWatchingGame();
            Open(CurtainKind.EndSession);
        }
        else if (IsActive && _state.Kind == CurtainKind.EndSession)
        {
            _state = CurtainRule.EndingReached(_state, stage, _time.GetUtcNow(), Timings);
            _surface.Update(View());
        }
    }

    /// <summary>Ending the session finished. When it stopped halfway the stream goes on: the person must see why. Otherwise the curtain
    /// waits for the end of the stream.</summary>
    public void EndSessionFinished(EndSessionResult result)
    {
        _live.EndingFinished(ended: result == EndSessionResult.Ended);
        if (_live.Current.Game.FollowedByPlaynite == false)
        {
            // An ending that stopped halfway may have closed the game before it did.
            TellGameGone();
        }

        if (result != EndSessionResult.Ended && _state.Kind == CurtainKind.EndSession)
        {
            Do(CurtainRule.End(_state), "ending the session stopped");
        }
    }

    /// <summary>The extension wrote its notice file.</summary>
    public void NoticeChanged()
    {
        if (_notices.Next() is not { } notice)
        {
            return;
        }

        // Playnite can say "stopped" while a game of the Xbox store still runs (D-CORTINA-FECHAR-SOZINHA): with that
        // game in front there is nothing to cover, and its window keeps being watched for the real end.
        if (Streaming && notice.Kind == PlayniteNoticeKind.Stopped && _live.Current.WatchedGame() is { } watched
            && _foreground.Read().Process?.Id == watched.Process.Id)
        {
            _notices.Log("stopped ignored: the game is still in front");
            return;
        }

        _watches.StopWatchingGame();
        if (!Streaming)
        {
            return;
        }

        if (notice.Kind == PlayniteNoticeKind.Stopped)
        {
            TellGameGone();
        }

        switch (notice.Kind)
        {
            case PlayniteNoticeKind.Starting:
                LogLauncherReport();
                _report = new LauncherGameReport(notice.Source, watched: On);
                _foreground.ForgetWindowedGame();
                _picture.ChooseCover(_state, processId: 0);
                Open(CurtainKind.Launch);
                break;
            case PlayniteNoticeKind.Cancelled:
                LogLauncherReport();
                Do(CurtainRule.Cancelled(_state, _time.GetUtcNow(), Timings), "the start was cancelled");
                break;
            default:
                // No start seen (the stream began with the game running): nothing was watched.
                _report ??= new LauncherGameReport(notice.Source, watched: false);
                LogLauncherReport();

                // With Playnite already in front there is nothing to cover.
                ForegroundWindow inFront = _foreground.Read();
                if (IsActive || !_foreground.IsPlaynite(inFront))
                {
                    _live.GameNamed(notice.Name);
                    _picture.ChooseCover(_state, processId: 0);
                    Open(CurtainKind.GameEnded);
                }
                else
                {
                    _watches.WatchPlaynite(inFront);
                }

                break;
        }
    }

    /// <summary>A game is about to be asked to close (overlay or View + Y).</summary>
    public void CloseStarted(string? game, string? processName = null)
    {
        if (!Streaming)
        {
            return;
        }

        _live.GameClosing(game);
        _watches.StopWatchingGame();
        IReadOnlyList<ProcessIdentity> running = processName is null ? [] : _processes.FindByNames([processName]);
        _picture.ChooseCover(_state, running.Count > 0 ? running[0].Id : 0);
        Open(CurtainKind.Close);
    }

    /// <summary>The close round is over. A game that was asked and has not left yet (<paramref name="stillClosing"/>)
    /// can take ~30 s more, so it stays covered up to <see cref="CurtainTimings.CloseLinger"/> and a window that asks
    /// something still takes the curtain away (D-CORTINA-FECHAR-DEMORADO). Any other game that stayed open is uncovered
    /// at once.</summary>
    public void CloseSettled(bool gone, bool stillClosing = false)
    {
        if (gone)
        {
            TellGameGone();
        }

        if (!IsActive || _state.Kind != CurtainKind.Close)
        {
            return;
        }

        if (gone)
        {
            Do(CurtainRule.GameLeft(_state, _time.GetUtcNow(), Timings), "the game left");
        }
        else if (stillClosing)
        {
            _state = CurtainRule.Linger(_state, Timings);
        }
        else
        {
            Do(CurtainRule.End(_state), "the game did not close");
        }
    }

    public void Tick()
    {
        if (_watches.GameSilentSince is { } silentSince)
        {
            LookForSilentGame(silentSince);
        }

        if (!IsActive)
        {
            return;
        }

        if (!On)
        {
            Do(CurtainRule.End(_state), "the switch was turned off");
            return;
        }

        if (!NeedsController)
        {
            _question.NotHeard();
        }

        ForegroundWindow seen = _foreground.Read();
        if (CameBack(seen))
        {
            return;
        }

        _foreground.Keep(seen);
        CurtainLauncher? store = _foreground.StoreOf(seen);
        _report?.Read(store);

        CurtainFront front = _foreground.Classify(_state, seen, store);
        if (front == CurtainFront.Target && _state.Kind == CurtainKind.Launch)
        {
            _picture.KeepIcon(seen.Process);
        }

        string why = _state.StreamOver ? "the stream is over"
            : front == CurtainFront.Question ? "a window asks something (" + _foreground.Name + ")"
            : _state.Kind == CurtainKind.Connect && !_foreground.IsPlaynite(seen) ? "the running game is in front"
            : _state.Kind == CurtainKind.Close && _live.Current.Game.FollowedByPlaynite == true ? "Playnite is in front but never said the game stopped"
            : "the target is in front";
        CurtainKind kind = _state.Kind;
        LiveCloseRequest? request = _live.Current.Game.CloseRequest;
        _state = CurtainRule.GameEnds(_state, request?.GoneAt + LeavingGameRule.WithoutWindow);
        if (request?.LeftAt is { } left)
        {
            Do(CurtainRule.GameLeft(_state, left, Timings), "the game left");
        }

        if (front != CurtainFront.Question)
        {
            Do(CurtainRule.AskAboutGame(_state, request?.Question ?? _live.Current.Ending?.HeldBy?.Question, _time.GetUtcNow(), Timings), "the game does not leave");
        }

        CurtainStep step = CurtainRule.Tick(_state, front, _time.GetUtcNow(), Timings);
        NoteStore(store, seen.Window, hide: step.Actions.HasFlag(CurtainActions.MinimizeFront));
        Do(step, why, leavesToAnswer: front == CurtainFront.Question);
        if (!IsActive && front == CurtainFront.Target)
        {
            LeftWithTargetInFront(kind, seen);
        }
    }

    /// <summary>From now on the window the curtain waited for is watched: Playnite's, or the game's after a start or after
    /// resuming.</summary>
    private void LeftWithTargetInFront(CurtainKind kind, ForegroundWindow seen)
    {
        if (_foreground.IsPlaynite(seen))
        {
            _watches.WatchPlaynite(seen);
        }

        if (kind is CurtainKind.Launch or CurtainKind.Connect && _foreground.Game is { } onScreen)
        {
            _watches.WatchGame(onScreen.Process, onScreen.Window);
            if (kind == CurtainKind.Launch && _live.Current.Game.Name is { Length: > 0 } name)
            {
                _targets.RememberName(onScreen.Process.Name, name);
            }
        }
    }

    /// <summary>Where the store is after this reading. Noted before the step is done: the question it may bring is about
    /// this store.</summary>
    private void NoteStore(CurtainLauncher? store, nint window, bool hide)
    {
        if (store is not { } launcher)
        {
            _live.StoreLeftFront();
        }
        else if (hide)
        {
            _live.StoreHidden(launcher, window);
        }
        else
        {
            _live.StoreInFront(launcher, window);
        }
    }

    /// <summary>A game restarts to apply its settings (D-CORTINA-JOGO-REINICIA): its window goes, the launcher shows for a
    /// moment and the same program comes back with a new window. The curtain leaves and the new window is watched.</summary>
    private bool CameBack(ForegroundWindow seen)
    {
        if (_state.Kind != CurtainKind.GameEnded || _live.Current.Game.Window is not { GoneAt: not null } gone
            || seen.Process is not { } back || seen.Window == 0
            || !string.Equals(back.Name, gone.Process.Name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        _foreground.Keep(seen);
        Do(CurtainRule.End(_state), "the game came back");
        _watches.WatchGame(back, seen.Window);
        return true;
    }

    /// <summary>Playnite's window went. With no game open and the gate there, that is the end of the stream, some seconds
    /// away. Ending the session from the overlay already has its curtain, and a Playnite held with the game did not leave.</summary>
    private void PlayniteWindowGone()
    {
        LiveSession known = _live.Current;
        if (!Streaming || !On || known.Ending is not null || known.Game.FollowedByPlaynite == true || known.WatchedGame() is not null
            || _heldGame?.Invoke() is not null || _gateRunning?.Invoke() != true)
        {
            return;
        }

        _watches.StopWatchingPlaynite();
        _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CurtainGameGone, "Playnite's window gone, with no game open");
        _live.PlayniteLeft();
        Open(CurtainKind.PlayniteLeft);
    }

    /// <summary>The window of the game went. Only the end of the game when something else is in front: a game that hides a
    /// window and keeps another one in front is still running.</summary>
    public void GameWindowGone()
    {
        if (!Streaming || !On || _live.Current.WatchedGame() is not { } game)
        {
            return;
        }

        if (IsHeld(game))
        {
            if (!_watches.GameWasHeld)
            {
                _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CurtainGameGone, "the overlay holds the game: its window is hidden until it is let go");
            }

            _watches.GameIsSilent(_time.GetUtcNow(), held: true);
            return;
        }

        ForegroundWindow seen = _foreground.Read();
        if (seen.Process?.Id == game.Process.Id || _watches.GameWasHeld)
        {
            return;
        }

        // A second event during the wait is the real end: the window was already hidden, and now it was destroyed.
        if (CurtainForeground.IsCopyOfFrozenWindow(seen) && _watches.GameSilentSince is null)
        {
            _watches.GameIsSilent(_time.GetUtcNow());
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CurtainGameGone, "the game does not answer yet; in front: " + seen.Process?.Name);
            return;
        }

        GameLeft(game, seen);
    }

    /// <summary>The game held by the overlay answers again and gets its window back, or it does not and its window is gone after
    /// all (D-CORTINA-PISCA-APOS-AJUSTE).</summary>
    private void LookForSilentGame(DateTimeOffset since)
    {
        LiveGameWindow? watched = _live.Current.WatchedGame();
        if (watched is not null && IsHeld(watched))
        {
            _watches.GameIsSilent(_time.GetUtcNow(), held: true);
            return;
        }

        // Let go by the overlay: the game may come back behind another window, and Playnite in front says nothing yet.
        bool wasHeld = _watches.GameWasHeld;
        ForegroundWindow seen = _foreground.Read();
        if (watched is not { } game || seen.Process?.Id == game.Process.Id || (wasHeld && _windows.HasShownWindow(game.Process)))
        {
            _watches.GameAnswers();
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CurtainGameGone, "the game answers again");
        }
        else if ((!wasHeld && _foreground.IsPlaynite(seen)) || _time.GetUtcNow() - since >= FrozenGameGrace)
        {
            GameLeft(game, seen);
        }
    }

    /// <summary>Whether the overlay keeps this game frozen. Such a game can neither hide nor close its window: Windows hides it
    /// after some seconds without an answer, whatever is in front (D-CORTINA-COM-OVERLAY-ABERTO).</summary>
    private bool IsHeld(LiveGameWindow game) => _heldGame?.Invoke()?.Id == game.Process.Id;

    private void GameLeft(LiveGameWindow game, ForegroundWindow seen)
    {
        _foreground.Keep(seen);
        _live.GameWindowGone(_time.GetUtcNow());
        _watches.StopWatchingGame();
        _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.CurtainGameGone, "game window gone; in front: " + _foreground.Name);
        _picture.ChooseCover(_state, processId: 0);
        Open(CurtainKind.GameEnded);
        GameLeftAlone?.Invoke(game.Process);
        if (_live.Current.Game.FollowedByPlaynite != true)
        {
            // Playnite already said "stopped", too early, or does not follow this game: nothing else will tell its end.
            TellGameGone();
        }
    }

    /// <summary>Not while the session is ending: the PC goes back to the person's own settings in a moment.</summary>
    private void TellGameGone()
    {
        if (Streaming && _live.Current.Ending is null)
        {
            GameGone?.Invoke();
        }
    }

    private void LogLauncherReport()
    {
        if (_report is { } report)
        {
            _report = null;
            _log.Write(DiagnosticLevel.Info, "launcher", DiagnosticEvents.LauncherGameReport, report.Line());
        }
    }
}
