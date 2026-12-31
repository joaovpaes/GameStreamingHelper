using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Session;

namespace GameStreamingHelper.Application.Transitions;

/// <summary>
/// The two windows the curtain waits to see go (ROADMAP REF10): the game's, for a game left by its own menu, and Playnite's,
/// for the person leaving by its menu (I43c). One of each at a time. Only the curtain's owner decides what it means.
/// </summary>
internal sealed class CurtainWatches
{
    private readonly IGameWindowWatch _watch;
    private readonly LiveSessionOwner _live;
    private readonly Action _gameGone;
    private readonly Action _playniteGone;
    private IDisposable? _watchingGame;

    /// <summary>Kept after it went, to tell the goodbye dialogs of the same program from a Playnite that came back.</summary>
    private (ProcessIdentity Process, nint Window)? _playnite;
    private IDisposable? _watchingPlaynite;

    /// <param name="watch">The events of Windows about a window.</param>
    /// <param name="live">Where the game's window is noted, and whether this profile has the curtain.</param>
    /// <param name="gameGone">The game's window went.</param>
    /// <param name="playniteGone">Playnite's window went.</param>
    public CurtainWatches(IGameWindowWatch watch, LiveSessionOwner live, Action gameGone, Action playniteGone)
    {
        _watch = watch;
        _live = live;
        _gameGone = gameGone;
        _playniteGone = playniteGone;
    }

    /// <summary>Since when Windows shows its own copy in the place of the game's window, which is still watched; null when it does
    /// not.</summary>
    public DateTimeOffset? GameSilentSince { get; private set; }

    /// <summary>True when its window went while the overlay held the game: the time to come back counts from the moment it was
    /// let go (D-CORTINA-COM-OVERLAY-ABERTO).</summary>
    public bool GameWasHeld { get; private set; }

    public void GameIsSilent(DateTimeOffset at, bool held = false)
    {
        GameSilentSince = at;
        GameWasHeld = held;
    }

    public void GameAnswers()
    {
        GameSilentSince = null;
        GameWasHeld = false;
    }

    public void WatchGame(ProcessIdentity process, nint window)
    {
        StopWatchingGame();
        if (!_live.Current.CurtainOn() || window == 0)
        {
            return;
        }

        _live.GameOnScreen(process, window);
        _watchingGame = _watch.Watch(process, window, _gameGone);
    }

    public void StopWatchingGame()
    {
        GameAnswers();
        _live.GameUnwatched();
        _watchingGame?.Dispose();
        _watchingGame = null;
    }

    public void WatchPlaynite(ForegroundWindow front)
    {
        if (front.Process is not { } process || front.Window == 0 || !_live.Current.CurtainOn()
            || (_watchingPlaynite is not null && _playnite == (process, front.Window)))
        {
            return;
        }

        StopWatchingPlaynite();
        _playnite = (process, front.Window);
        _watchingPlaynite = _watch.Watch(process, front.Window, _playniteGone);
    }

    public void StopWatchingPlaynite()
    {
        _watchingPlaynite?.Dispose();
        _watchingPlaynite = null;
    }

    /// <summary>Another window of the Playnite whose main window was watched: one of its goodbye dialogs.</summary>
    public bool IsLeftoverOfPlaynite(ProcessIdentity process, nint window) =>
        _playnite is { } left && left.Process.Id == process.Id && left.Window != window;
}
