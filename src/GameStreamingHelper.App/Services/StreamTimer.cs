using System.Windows.Threading;

namespace GameStreamingHelper.App.Services;

/// <summary>
/// The timer of everything shown during a stream: the overlay, the curtain, the alert of closing a game and the card of the
/// controller (D-OVERLAY-TRANCO-PLAYNITE). It ticks before anything else its thread has to do. WPF runs what has the priority of
/// the input or a lower one (a <see cref="DispatcherTimer"/> made with no priority has the "background" one) only when nothing is
/// left to draw and Windows says that the thread has no message waiting. With the "background" one the overlay stopped answering
/// the controller for up to 1 s over Playnite; with the one of the input, a rehearsal with heavy drawing stopped for 0.5 s each
/// time. What runs in a tick must stay short: what is drawn waits for it.
/// </summary>
internal static class StreamTimer
{
    /// <summary>A timer of this thread, stopped, that ticks every <paramref name="interval"/>.</summary>
    public static DispatcherTimer Every(TimeSpan interval) => new(DispatcherPriority.Send) { Interval = interval };
}
