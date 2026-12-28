using System.Windows.Threading;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.App.Tests.Rendering;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Overlay;

/// <summary>D-OVERLAY-TRANCO-PLAYNITE: the tick of the overlay waited for everything else its thread had to do.</summary>
public sealed class StreamTimerTests
{
    private const int Waiting = 1000;

    /// <summary>What may keep the thread of the overlay busy: the input and what is drawn.</summary>
    public static TheoryData<DispatcherPriority> Work => [DispatcherPriority.Input, DispatcherPriority.Render];

    [Theory]
    [MemberData(nameof(Work))]
    public void The_overlay_ticks_with_work_still_waiting(DispatcherPriority work) =>
        DoneBeforeTheTick(work, due =>
        {
            var ticker = new DispatcherOverlayClock(TimeProvider.System).CreateTicker(TimeSpan.FromMilliseconds(16));
            ticker.Tick += due;
            ticker.Start();
            return ticker.Stop;
        }).ShouldBe(0);

    [Theory]
    [MemberData(nameof(Work))]
    public void The_other_timers_of_a_stream_tick_with_work_still_waiting(DispatcherPriority work) =>
        DoneBeforeTheTick(work, due => StartTimer(StreamTimer.Every(TimeSpan.FromMilliseconds(16)), due)).ShouldBe(0);

    /// <summary>The proof that the check sees the defect: a timer made with no priority waits for all the input, and one with
    /// the priority of the input, which the overlay had until 2026-12-28, for all that is drawn.</summary>
    [Theory]
    [InlineData(DispatcherPriority.Background, DispatcherPriority.Input)]
    [InlineData(DispatcherPriority.Input, DispatcherPriority.Render)]
    public void A_timer_of_a_lower_priority_waits_for_all_the_work(DispatcherPriority timer, DispatcherPriority work) =>
        DoneBeforeTheTick(work, due => StartTimer(new DispatcherTimer(timer) { Interval = TimeSpan.FromMilliseconds(16) }, due)).ShouldBe(Waiting);

    private static Action StartTimer(DispatcherTimer timer, Action due)
    {
        timer.Tick += (_, _) => due();
        timer.Start();
        return timer.Stop;
    }

    /// <summary>Starts a timer, lets it come due together with work that keeps coming, and counts how much of that work
    /// went ahead of the first tick.</summary>
    private static int DoneBeforeTheTick(DispatcherPriority work, Func<Action, Action> start) => Sta.Run(() =>
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        var frame = new DispatcherFrame();
        int done = 0;
        int? before = null;

        void Next()
        {
            if (++done < Waiting)
            {
                _ = dispatcher.InvokeAsync(Next, work);
            }
        }

        Action stop = start(() =>
        {
            before ??= done;
            frame.Continue = false;
        });

        var first = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(16) };
        first.Tick += (_, _) =>
        {
            first.Stop();
            _ = dispatcher.InvokeAsync(Next, work);
        };
        first.Start();

        // Both are late by now: Windows calls them in the same turn.
        Thread.Sleep(60);
        Dispatcher.PushFrame(frame);
        stop();
        return before ?? -1;
    });
}
