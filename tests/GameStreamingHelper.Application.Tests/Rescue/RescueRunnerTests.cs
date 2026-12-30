using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Application.Tests.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Rescue;

/// <summary>E13 (decision in ADR 0027): the order of the rescue mode, and that what fails does not stop the rest.</summary>
public sealed class RescueRunnerTests
{
    private readonly FakeWork _work = new();
    private readonly TimerClock _time = new(DateTimeOffset.UnixEpoch);
    private readonly ListDiagnosticLog _log = new();
    private readonly List<RescueLine> _shown = [];

    [Fact]
    public async Task With_a_stuck_app_and_a_frozen_game_all_of_it_goes_back_in_order()
    {
        (await RunAsync()).ShouldBeTrue();

        _work.Done.ShouldBe(["take over", "put back", "rtss", "app"]);
        _shown.ShouldBe(
        [
            new RescueLine(RescueTask.TakeOver, RescueStatus.Working),
            new RescueLine(RescueTask.TakeOver, RescueStatus.Done, "Ended"),
            new RescueLine(RescueTask.Frozen, RescueStatus.Working),
            new RescueLine(RescueTask.Frozen, RescueStatus.Done, "Resumed"),
            new RescueLine(RescueTask.Pc, RescueStatus.Working),
            new RescueLine(RescueTask.Pc, RescueStatus.Done, "Restored", _work.Pc.Notices),
            new RescueLine(RescueTask.Rtss, RescueStatus.Working),
            new RescueLine(RescueTask.Rtss, RescueStatus.Done, "Opened"),
            new RescueLine(RescueTask.App, RescueStatus.Working),
            new RescueLine(RescueTask.App, RescueStatus.Done, "Open"),
        ]);
    }

    [Fact]
    public async Task On_a_PC_that_is_right_nothing_is_said_to_have_changed()
    {
        _work.App = AppTakeoverResult.NotOpen;
        _work.Frozen = ResumeResult.NothingPaused;
        _work.Pc = new SessionRestoreResult { Status = RestoreStatus.NothingToDo };
        _work.Rtss = RescueRtss.Open;

        (await RunAsync()).ShouldBeTrue();

        Last().Take(4).ShouldAllBe(line => line.Status == RescueStatus.NothingToDo);
        Last()[^1].Status.ShouldBe(RescueStatus.Done);
    }

    // Two of them would change the screen at the same time.
    [Fact]
    public async Task With_the_old_app_still_open_nothing_else_is_done()
    {
        _work.App = AppTakeoverResult.StillOpen;

        (await RunAsync()).ShouldBeFalse();

        _work.Done.ShouldBe(["take over"]);
        Last()[0].ShouldBe(new RescueLine(RescueTask.TakeOver, RescueStatus.Failed, "StillOpen"));
        Last().Skip(1).ShouldAllBe(line => line.Status == RescueStatus.Skipped);
    }

    [Fact]
    public async Task What_did_not_go_back_is_told_and_the_app_opens_all_the_same()
    {
        _work.Frozen = ResumeResult.Failed;
        _work.Pc = new SessionRestoreResult { Status = RestoreStatus.Failed, Notices = [new UserNotice(UserNotice.SettingsInvalid)] };

        (await RunAsync()).ShouldBeFalse();

        _work.Done.ShouldBe(["take over", "put back", "rtss", "app"]);
        Last()[1].Status.ShouldBe(RescueStatus.Failed);
        Last()[2].ShouldBe(new RescueLine(RescueTask.Pc, RescueStatus.Failed, "Failed", _work.Pc.Notices));
        Last()[4].Status.ShouldBe(RescueStatus.Done);
    }

    [Theory]
    [InlineData(RescueRtss.NotInstalled, RescueStatus.NothingToDo)]
    [InlineData(RescueRtss.Closed, RescueStatus.NothingToDo)]
    [InlineData(RescueRtss.DidNotOpen, RescueStatus.Failed)]
    public async Task RTSS_only_fails_when_it_was_asked_to_open(RescueRtss rtss, RescueStatus expected)
    {
        _work.Rtss = rtss;

        (await RunAsync()).ShouldBe(expected != RescueStatus.Failed);

        Last()[3].ShouldBe(new RescueLine(RescueTask.Rtss, expected, rtss.ToString()));
    }

    [Fact]
    public async Task An_app_that_does_not_open_is_told()
    {
        _work.Opens = false;

        (await RunAsync()).ShouldBeFalse();

        Last()[4].ShouldBe(new RescueLine(RescueTask.App, RescueStatus.Failed, "DidNotOpen"));
    }

    [Theory]
    [InlineData("take over", RescueTask.TakeOver, false)]
    [InlineData("put back", RescueTask.Frozen, true)]
    [InlineData("rtss", RescueTask.Rtss, true)]
    [InlineData("app", RescueTask.App, true)]
    public async Task An_unexpected_error_is_one_line_and_never_the_end(string where, RescueTask task, bool goesOn)
    {
        _work.FailsAt = where;

        (await RunAsync()).ShouldBeFalse();

        Last()[(int)task].ShouldBe(new RescueLine(task, RescueStatus.Failed, "Error"));
        _work.Done.Contains("app").ShouldBe(goesOn);
        _log.Entries.ShouldNotContain(line => line.Message.Contains("secret folder", StringComparison.Ordinal));
        Last().ShouldAllBe(line => line.IsOver);
    }

    // The screen would never leave "working", and the app would undo the same things at the same time.
    [Fact]
    public async Task A_restore_that_never_ends_is_told_and_the_app_waits_for_the_rescue_to_close()
    {
        _work.Never = new TaskCompletionSource();

        var run = RunAsync();
        while (!run.IsCompleted)
        {
            _time.Advance(TimeSpan.FromSeconds(10));
            await Task.Yield();
        }

        (await run).ShouldBeFalse();
        Last()[1].Status.ShouldBe(RescueStatus.Done);
        Last()[2].ShouldBe(new RescueLine(RescueTask.Pc, RescueStatus.Failed, "Timeout"));
        Last()[4].Status.ShouldBe(RescueStatus.Skipped);
        _work.Done.ShouldBe(["take over", "put back", "rtss"]);
    }

    [Fact]
    public async Task Another_rescue_ends_this_one_at_once()
    {
        _work.Never = new TaskCompletionSource();
        using var closing = new CancellationTokenSource();

        var run = new RescueRunner(_work, _time, _log).RunAsync(_shown.Add, closing.Token);
        await closing.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(run);
        _work.Done.ShouldBe(["take over", "put back"]);
    }

    private Task<bool> RunAsync() => new RescueRunner(_work, _time, _log).RunAsync(_shown.Add, TestContext.Current.CancellationToken);

    /// <summary>The lines as they are on the screen at the end.</summary>
    private RescueLine[] Last() => [.. RescueLine.All.Select(line => _shown.LastOrDefault(shown => shown.Task == line.Task) ?? line)];

    private sealed class FakeWork : IRescueWork
    {
        public List<string> Done { get; } = [];

        public string? FailsAt { get; set; }

        public AppTakeoverResult App { get; set; } = AppTakeoverResult.Ended;

        public ResumeResult Frozen { get; set; } = ResumeResult.Resumed;

        public SessionRestoreResult Pc { get; set; } = new() { Status = RestoreStatus.Restored };

        public RescueRtss Rtss { get; set; } = RescueRtss.Opened;

        public bool Opens { get; set; } = true;

        /// <summary>The restore stops after the game was let go.</summary>
        public TaskCompletionSource? Never { get; set; }

        public Task<AppTakeoverResult> TakeOverAsync(CancellationToken cancellationToken) => Do("take over", App);

        public async Task PutPcBackAsync(IPcBackProgress progress, CancellationToken cancellationToken)
        {
            await Do("put back", true);
            progress.Resumed(Frozen);
            if (Never is not null)
            {
                await Never.Task;
            }

            progress.PutBack(Pc);
        }

        public Task<RescueRtss> OpenRtssAsync(CancellationToken cancellationToken) => Do("rtss", Rtss);

        public Task<bool> OpenAppAsync(CancellationToken cancellationToken) => Do("app", Opens);

        private Task<T> Do<T>(string what, T answer)
        {
            Done.Add(what);
            return what == FailsAt ? Task.FromException<T>(new InvalidOperationException("secret folder")) : Task.FromResult(answer);
        }
    }
}
