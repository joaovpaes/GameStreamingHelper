using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Rescue;

/// <summary>E13 (decision in ADR 0027): a healthy app leaves when it is asked, and only a stuck one is ended.</summary>
public sealed class AppTakeoverTests
{
    private readonly FakeCopies _copies = new();
    private readonly ListDiagnosticLog _log = new();

    [Fact]
    public async Task With_no_app_open_there_is_nothing_to_do()
    {
        (await RunAsync()).ShouldBe(AppTakeoverResult.NotOpen);

        _copies.Done.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_healthy_app_leaves_by_itself()
    {
        _copies.Add(1, hears: true, leaves: true);

        (await RunAsync()).ShouldBe(AppTakeoverResult.Left);

        _copies.Done.ShouldBe(["ask 1", "wait 1"]);
    }

    [Fact]
    public async Task An_app_that_hears_and_does_not_leave_is_ended()
    {
        _copies.Add(1, hears: true, leaves: false);

        (await RunAsync()).ShouldBe(AppTakeoverResult.Ended);

        _copies.Done.ShouldBe(["ask 1", "wait 1", "end 1"]);
    }

    // It would only make the person wait: nobody is there to answer.
    [Fact]
    public async Task An_app_that_cannot_hear_is_ended_without_waiting()
    {
        _copies.Add(1, hears: false, leaves: false);

        (await RunAsync()).ShouldBe(AppTakeoverResult.Ended);

        _copies.Done.ShouldBe(["ask 1", "end 1"]);
    }

    [Fact]
    public async Task Of_more_than_one_the_worst_answer_counts()
    {
        _copies.Add(1, hears: false, leaves: false, ends: false);
        _copies.Add(2, hears: true, leaves: true);

        (await RunAsync()).ShouldBe(AppTakeoverResult.StillOpen);

        _copies.Done.ShouldBe(["ask 1", "end 1", "ask 2", "wait 2"]);
        _log.Lines(DiagnosticEvents.RescueFailed).ShouldBe(["the app that was open: StillOpen"]);
    }

    private Task<AppTakeoverResult> RunAsync() => new AppTakeover(_copies, _log).RunAsync(TestContext.Current.CancellationToken);

    private sealed class FakeCopies : IAppCopies
    {
        private readonly List<(ProcessIdentity Copy, bool Hears, bool Leaves, bool Ends)> _open = [];

        public List<string> Done { get; } = [];

        public void Add(int id, bool hears, bool leaves, bool ends = true) =>
            _open.Add((new ProcessIdentity(id, "app", DateTimeOffset.UnixEpoch), hears, leaves, ends));

        public IReadOnlyList<ProcessIdentity> Others() => [.. _open.Select(one => one.Copy)];

        public bool AskToLeave(ProcessIdentity copy) => Do("ask", copy).Hears;

        public Task<bool> WaitForExitAsync(ProcessIdentity copy, TimeSpan timeout, CancellationToken cancellationToken) =>
            Task.FromResult(Do("wait", copy).Leaves);

        public Task<bool> EndAsync(ProcessIdentity copy, CancellationToken cancellationToken) => Task.FromResult(Do("end", copy).Ends);

        private (ProcessIdentity Copy, bool Hears, bool Leaves, bool Ends) Do(string what, ProcessIdentity copy)
        {
            Done.Add($"{what} {copy.Id}");
            return _open.Single(one => one.Copy == copy);
        }
    }
}
