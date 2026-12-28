using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.DesktopWindows;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.CloseGame;

/// <summary>X or Y on the game, on the Windows tab of the overlay (D-JANELAS-FECHAR-JOGO, addendum 10 of
/// docs/adr/0021-tela-janelas-do-overlay.md): what the button did, and from there on the round of "Close the game".</summary>
public sealed class CloseGameWindowsTabTests : CloseGameServiceTest
{
    private readonly List<string> _events = [];

    public CloseGameWindowsTabTests()
    {
        _service.Closing += name => _events.Add("closing " + name);
        _service.Closed += result => _events.Add("closed " + result);
    }

    private Task<CloseGameOutcome> ActAsync(WindowActionStatus status, WindowActionBlock block = WindowActionBlock.None, ProcessIdentity? game = null, Action? act = null, bool elevated = false)
    {
        ProcessIdentity target = game ?? _game;
        return _service.HandleWindowAsync(
            target,
            elevated,
            () =>
            {
                _events.Add("act");
                act?.Invoke();
                return Task.FromResult(new WindowActionOutcome(status, target.Name, block));
            },
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_curtain_hears_of_it_before_the_window_is_asked_and_how_it_ended_after()
    {
        CloseGameOutcome outcome = await ActAsync(WindowActionStatus.Requested, act: () => _env.Running.Remove(_game));

        outcome.ShouldBe(new CloseGameOutcome(CloseGameResult.Closed, "Charlie"));
        _events.ShouldBe(["closing Charlie", "act", "closed Closed"]);
        _env.Calls.ShouldContain("front:Playnite.FullscreenApp");
        _live.Current.Game.CloseRequest!.Process.ShouldBe(_game);
    }

    [Fact]
    public async Task A_game_that_stays_waits_for_Close_the_game_and_is_not_ended()
    {
        (await ActAsync(WindowActionStatus.Requested)).Result.ShouldBe(CloseGameResult.AwaitingConfirmation);

        _service.PendingConfirmation.ShouldBe(_game);
        _env.Running.ShouldContain(_game);
    }

    [Fact]
    public async Task One_after_the_end_of_a_stream_keeps_its_own_confirmation()
    {
        _service.Reset();

        await ActAsync(WindowActionStatus.Requested);

        _service.PendingConfirmation.ShouldBe(_game);
    }

    [Fact]
    public async Task Asked_again_it_only_asks_again()
    {
        await ActAsync(WindowActionStatus.Requested);

        (await ActAsync(WindowActionStatus.Requested)).Result.ShouldBe(CloseGameResult.AwaitingConfirmation);

        _env.Calls.ShouldNotContain(call => call.StartsWith("kill", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Ending_without_confirming_also_counts_here()
    {
        _settings.Current = Settings(force: true);

        (await ActAsync(WindowActionStatus.Requested)).Result.ShouldBe(CloseGameResult.Forced);

        _env.Calls.ShouldContain("killTree:200");
    }

    [Fact]
    public async Task An_ended_game_brings_the_launcher_back()
    {
        (await ActAsync(WindowActionStatus.Ended)).ShouldBe(new CloseGameOutcome(CloseGameResult.Forced, "Charlie"));

        _env.Calls.ShouldContain("front:Playnite.FullscreenApp");
        _log.Lines(DiagnosticEvents.CloseForced).ShouldBe(["ended 'Charlie' from the windows tab"]);
    }

    /// <summary>The window went between the question and the answer: the program may still be on its way out.</summary>
    [Fact]
    public async Task A_window_that_went_is_not_yet_a_game_that_closed()
    {
        (await ActAsync(WindowActionStatus.Gone)).Result.ShouldBe(CloseGameResult.AwaitingConfirmation);

        _env.Running.Remove(_game);
        (await ActAsync(WindowActionStatus.Gone)).Result.ShouldBe(CloseGameResult.Closed);
    }

    [Theory]
    [InlineData(WindowActionStatus.Blocked, WindowActionBlock.Protected, CloseGameResult.Protected)]
    [InlineData(WindowActionStatus.Blocked, WindowActionBlock.NoSession, CloseGameResult.NoSession)]
    [InlineData(WindowActionStatus.NotAllowed, WindowActionBlock.None, CloseGameResult.AccessDenied)]
    [InlineData(WindowActionStatus.Refused, WindowActionBlock.None, CloseGameResult.AccessDenied)]
    [InlineData(WindowActionStatus.Failed, WindowActionBlock.None, CloseGameResult.ForceFailed)]
    public async Task What_did_not_work_is_told_and_nobody_waits_for_it(WindowActionStatus status, WindowActionBlock block, CloseGameResult expected)
    {
        (await ActAsync(status, block)).ShouldBe(new CloseGameOutcome(expected, "Charlie"));

        _env.Calls.ShouldBeEmpty();
        _service.PendingConfirmation.ShouldBeNull();
        _events[^1].ShouldBe("closed " + expected);
    }

    /// <summary>ADR 0016: what was open before the stream is never ended by the round, not even with "end without confirming".</summary>
    [Fact]
    public async Task A_game_open_before_the_stream_is_waited_for_and_left_alone()
    {
        _settings.Current = Settings(force: true);
        ProcessIdentity old = _env.Start(500, "Echo", _sessionStart.AddHours(-1));

        CloseGameOutcome outcome = await ActAsync(WindowActionStatus.Requested, game: old);

        outcome.ShouldBe(new CloseGameOutcome(CloseGameResult.Protected, "Echo", CloseGameProtectionReason.StartedBeforeSession));
        _env.Running.ShouldContain(old);
        _service.PendingConfirmation.ShouldBeNull();
        _env.Calls.ShouldBe(["wait:500:5000"]);
        _log.Lines(DiagnosticEvents.CloseProtected).ShouldHaveSingleItem().ShouldContain("it is left as it is");

        (await ActAsync(WindowActionStatus.Requested, game: old, act: () => _env.Running.Remove(old))).Result.ShouldBe(CloseGameResult.Closed);
    }

    [Fact]
    public async Task With_the_stream_over_nobody_waits_for_the_game()
    {
        _settings.Current = Settings(force: true);

        (await ActAsync(WindowActionStatus.Requested, act: () => _store.Content = null)).Result.ShouldBe(CloseGameResult.NoSession);

        _env.Calls.ShouldBeEmpty();
        _env.Running.ShouldContain(_game);
    }

    [Fact]
    public async Task A_session_that_could_not_be_undone_is_not_a_stream()
    {
        _store.Content = SessionSnapshotSerializer.Serialize(
            SessionSnapshot.Create("sessao-1", BootIdentity.Unknown, _sessionStart, []).WithState(SessionState.RevertFailed));

        (await ActAsync(WindowActionStatus.Requested)).Result.ShouldBe(CloseGameResult.NoSession);

        _service.PendingConfirmation.ShouldBeNull();
    }

    [Fact]
    public async Task A_game_of_administrator_is_waited_for_through_the_task()
    {
        await ActAsync(WindowActionStatus.Requested, elevated: true);

        _env.Calls.ShouldContain("waitElevated:200:5000");
    }

    [Fact]
    public async Task While_another_round_goes_on_the_window_is_not_touched()
    {
        _env.WaitGate = new TaskCompletionSource();
        Task<CloseGameOutcome> first = ActAsync(WindowActionStatus.Requested);
        _events.Clear();

        (await ActAsync(WindowActionStatus.Requested)).Result.ShouldBe(CloseGameResult.Busy);

        _events.ShouldBeEmpty();
        _env.WaitGate.SetResult();
        await first;
        (await ActAsync(WindowActionStatus.Ended)).Result.ShouldBe(CloseGameResult.Forced);
    }

    [Fact]
    public async Task One_that_breaks_frees_the_next_round()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => ActAsync(WindowActionStatus.Requested, act: () => throw new InvalidOperationException("broken")));

        _events[^1].ShouldBe("closed ForceFailed");
        (await ActAsync(WindowActionStatus.Ended)).Result.ShouldBe(CloseGameResult.Forced);
    }
}
