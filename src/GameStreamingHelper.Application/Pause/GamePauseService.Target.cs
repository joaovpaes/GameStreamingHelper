using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Domain.Transitions;

namespace GameStreamingHelper.Application.Pause;

/// <summary>Which game to freeze: the one Playnite points at, or the one in front when the overlay opened.</summary>
public sealed partial class GamePauseService
{
    /// <summary>Whether the window in front may be a game to freeze, by its name alone: a quick look before the opening, with
    /// no line in the log. The pause itself decides again, with everything it knows.</summary>
    public bool MayPause(ForegroundWindow foreground)
    {
        ArgumentNullException.ThrowIfNull(foreground);

        AppSettings settings = _settings.Current;
        return foreground is { Status: ForegroundStatus.Found or ForegroundStatus.Elevated, Process.Name: { } name }
            && CloseGameProtection.CheckName(name, settings) == CloseGameProtectionReason.None
            && KnownLaunchers.Of(name) is null
            && !settings.Controller.Overlay.IsPauseException(name);
    }

    /// <summary>What Playnite says first, the window in front otherwise.
    /// Every outcome says where the target came from.</summary>
    private (GameCandidate? Game, PauseOutcome Refused, string Source) FindTarget(
        ForegroundWindow foreground, DateTimeOffset sessionStartedAt, AppSettings settings, PauseTargetResolver targets)
    {
        // A game found while the overlay combo was held is only checked here (PV2).
        PauseTargetResult? fromPlaynite = targets.Resolve(settings, usePrepared: true);
        if (fromPlaynite is null or { OnlyStores: true })
        {
            if (fromPlaynite is not null)
            {
                // Another game may be in front meanwhile.
                _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseTarget, "target: the game Playnite points at is still in its store ('"
                    + (fromPlaynite.Game?.Process.Name ?? "more than one") + "'); the window in front decides");
            }

            (GameCandidate? front, PauseOutcome frontOutcome) = FindGame(foreground, sessionStartedAt, settings);
            return (front, frontOutcome with { Source = PauseTargetSources.Front }, PauseTargetSources.Front);
        }

        PauseOutcome outcome = (fromPlaynite.Refused ?? new PauseOutcome(PauseResult.Paused)) with { Source = fromPlaynite.Source };
        if (fromPlaynite.Game is null)
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseSkipped, "not paused: the game Playnite points at was refused (" + outcome.Result + (outcome.Detail is null ? string.Empty : ", " + outcome.Detail) + "; target: " + fromPlaynite.Source + ")");
        }
        else
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseTarget, "target: " + fromPlaynite.Source + " ('" + fromPlaynite.Game.Process.Name + "')"
                + (fromPlaynite.Prepared ? "; found while the combo was held" : string.Empty));
        }

        return (fromPlaynite.Game, outcome, fromPlaynite.Source);
    }

    private (GameCandidate? Game, PauseOutcome Refused) FindGame(ForegroundWindow foreground, DateTimeOffset sessionStartedAt, AppSettings settings)
    {
        if (foreground.Status == ForegroundStatus.NotInspectable)
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseSkipped, "not paused: the program in front could not be identified");
            return (null, new PauseOutcome(PauseResult.NotInspectable));
        }

        if (foreground.Status is not (ForegroundStatus.Found or ForegroundStatus.Elevated) || foreground.Process is not { } process)
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseSkipped, "not paused: no window was in front");
            return (null, new PauseOutcome(PauseResult.NoTarget));
        }

        CloseGameProtectionReason reason = CloseGameProtection.Check(process, sessionStartedAt, settings);
        if (reason == CloseGameProtectionReason.None)
        {
            if (KnownLaunchers.Of(process.Name) is not null)
            {
                // Frozen on the way to a game, a store can hold the game back.
                _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseSkipped, "not paused: '" + process.Name + "' is a store's program, not the game");
                return (null, new PauseOutcome(PauseResult.Protected, "a store's program"));
            }

            return (new GameCandidate(process, foreground.Window, foreground.Status == ForegroundStatus.Elevated), new PauseOutcome(PauseResult.Paused));
        }

        if (reason != CloseGameProtectionReason.Launcher)
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseSkipped, "not paused: '" + process.Name + "' is protected (" + Describe(reason) + ")");
            return (null, new PauseOutcome(PauseResult.Protected, Describe(reason)));
        }

        LauncherGames found = GameTargetFinder.FindLauncherGames(_windows, process, sessionStartedAt, settings);
        if (found.Games.Count == 1)
        {
            return (found.Games[0], new PauseOutcome(PauseResult.Paused));
        }

        if (found.Games.Count > 1)
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseSkipped, "not paused: the launcher started more than one program with a window; the app does not guess");
            return (null, new PauseOutcome(PauseResult.AmbiguousTarget));
        }

        if (found.NotInspectable > 0)
        {
            _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseSkipped, "not paused: the game the launcher started could not be identified");
            return (null, new PauseOutcome(PauseResult.NotInspectable));
        }

        _log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.PauseSkipped, "not paused: '" + process.Name + "' is the launcher and started no game with a window");
        return (null, new PauseOutcome(PauseResult.Protected, "the launcher started no game with a window"));
    }
}
