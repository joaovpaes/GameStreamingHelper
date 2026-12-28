using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.Domain.Session;

/// <summary>What the late readback of the display mode should do.</summary>
public enum LateModeAction
{
    /// <summary>The streaming resolution is still in place.</summary>
    Keep,

    /// <summary>Windows put the previous mode back by itself: set the streaming resolution again.</summary>
    Reapply,

    /// <summary>Not this app's business any more (session reverted, already retried, or
    /// someone else picked another mode): only log it.</summary>
    LeaveAlone,
}

/// <summary>
/// Rules against D-HDR-RES (F-3): right after an HDR switch the display re-trains and
/// Windows re-applies its saved mode, which can silently undo the resolution set just
/// after it (docs/adr/0010-hdr-antes-da-resolucao.md, addendum F-3).
/// </summary>
public static class DisplayModeRecovery
{
    /// <summary>Minimum time between an actual HDR switch and the next display change. In
    /// the author's log, every failure came 58–67 ms after the switch and every session
    /// with 134 ms or more kept its resolution; 300 ms leaves a margin and stays far
    /// inside the start budget (P3).</summary>
    public static readonly TimeSpan HdrSettleTime = TimeSpan.FromMilliseconds(300);

    /// <summary>How much longer to wait after an HDR switch, given the time already spent
    /// since it (confirming it counts).</summary>
    public static TimeSpan RemainingSettle(TimeSpan elapsedSinceSwitch) =>
        elapsedSinceSwitch >= HdrSettleTime ? TimeSpan.Zero : HdrSettleTime - elapsedSinceSwitch;

    /// <summary>Decides what to do when the mode is read again a few seconds after the change.</summary>
    /// <param name="expected">The streaming resolution this app set.</param>
    /// <param name="previous">The mode the display had just before that change.</param>
    /// <param name="now">The mode the display has now.</param>
    /// <param name="stillApplied">False once the session was reverted or the resolution changed again.</param>
    /// <param name="alreadyReapplied">The streaming resolution was already set again once.</param>
    public static LateModeAction DecideLateCheck(
        Resolution expected,
        Resolution previous,
        Resolution now,
        bool stillApplied,
        bool alreadyReapplied)
    {
        if (now == expected)
        {
            return LateModeAction.Keep;
        }

        // Only the defect's own signature (back to exactly the previous mode, while the
        // session still holds the change) is retried, and only once: never fight a mode
        // someone else chose, nor undo the end of the session.
        return stillApplied && !alreadyReapplied && now == previous
            ? LateModeAction.Reapply
            : LateModeAction.LeaveAlone;
    }

    /// <summary>Decides what to do when a game closed and the stream goes on (D-TELA-VOLTA-APOS-JOGO). A game that leaves
    /// exclusive full screen makes Windows put back the mode it has saved, and the streaming resolution is never saved
    /// (P2). A game can also leave another refresh rate behind. Any other resolution was chosen by someone.</summary>
    /// <param name="expected">The streaming resolution this app set.</param>
    /// <param name="saved">The mode Windows has saved, which is the user's own.</param>
    /// <param name="now">The mode the display has now.</param>
    /// <param name="sameRefreshRate">The game left no other refresh rate behind.</param>
    public static LateModeAction DecideAfterGame(Resolution expected, Resolution saved, Resolution now, bool sameRefreshRate) =>
        now == expected && sameRefreshRate ? LateModeAction.Keep
        : now == expected || now == saved ? LateModeAction.Reapply
        : LateModeAction.LeaveAlone;
}
