using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Tests.CloseGame;
using GameStreamingHelper.Application.Transitions;
using GameStreamingHelper.Domain.Transitions;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Transitions;

/// <summary>D-CORTINA-SAI-ANTES-AO-ENCERRAR: a game that leaves close to the limit of the curtain, or after it, stays covered until
/// Playnite says it stopped. The whole way, with whoever closes the game and the readings of the app.</summary>
public sealed class CurtainLateExitTests : CurtainServiceTest
{
    /// <summary>Playnite says a game stopped up to 7.4 s after it left (163 measured).</summary>
    private const double SlowNotice = 7.25;

    // Null: it never leaves, and the app ends it.
    [Theory]
    [InlineData(null)]
    [InlineData(4.0)]
    [InlineData(30.0)]
    [InlineData(38.0)]
    [InlineData(44.0)]
    [InlineData(45.5)]
    public async Task A_game_that_was_asked_to_close(double? leavesAfter)
    {
        GameInFrontAfterStart();
        _screen.Clear();
        (CloseGameService closer, _, SteppedWaits waits) = WhoClosesGames();
        _env.OnCloseWindow = HidesItsWindow;

        Task<CloseGameOutcome> round = closer.HandleComboAsync(TestContext.Current.CancellationToken);
        PassUntilItLeaves(waits, leavesAfter);
        await round.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await SettledAsync(closer);

        StaysUntilPlayniteSaysItStopped(waits, CurtainKind.Close);
    }

    [Theory]
    [InlineData(4.0)]
    [InlineData(38.0)]
    [InlineData(44.0)]
    public async Task A_game_the_person_left_by_its_own_menu(double leavesAfter)
    {
        GameInFrontAfterStart();
        _screen.Clear();
        (CloseGameService closer, _, SteppedWaits waits) = WhoClosesGames();
        Task following = Task.CompletedTask;
        _service.GameLeftAlone += process => following = closer.FollowLeftAsync(process, TestContext.Current.CancellationToken);

        HidesItsWindow();
        _windowGone!();
        await following;
        PassUntilItLeaves(waits, leavesAfter);
        await SettledAsync(closer);

        StaysUntilPlayniteSaysItStopped(waits, CurtainKind.GameEnded);
    }

    // The app reads the window in front on its own clock: that may fall between the end of the game and being told of it.
    [Fact]
    public async Task A_reading_right_after_the_app_ended_the_game()
    {
        GameInFrontAfterStart();
        _screen.Clear();
        (CloseGameService closer, _, SteppedWaits waits) = WhoClosesGames(beforeSettled: _service.Tick);
        _env.OnCloseWindow = HidesItsWindow;

        Task<CloseGameOutcome> round = closer.HandleComboAsync(TestContext.Current.CancellationToken);
        PassUntilItLeaves(waits, leavesAfter: null);
        await round.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await SettledAsync(closer);

        StaysUntilPlayniteSaysItStopped(waits, CurtainKind.Close);
    }

    private void HidesItsWindow()
    {
        _env.WithoutWindow.Add(_game.Id);
        _fakes.Search.InFolder.Clear();
        _env.Focus(_playnite);
    }

    private void PassUntilItLeaves(SteppedWaits waits, double? leavesAfter)
    {
        DateTimeOffset asked = _time.Now;
        TimeSpan leaves = leavesAfter is { } seconds ? TimeSpan.FromSeconds(seconds) : TimeSpan.MaxValue;
        while (_env.Running.Contains(_game))
        {
            (_time.Now - asked).ShouldBeLessThan(TimeSpan.FromSeconds(60), "the app ends a stuck game before that");
            Pass(waits, CurtainService.ReadInterval);
            if (_time.Now - asked >= leaves)
            {
                _env.Running.Remove(_game);
            }
        }

        Pass(waits, CurtainService.ReadInterval);
    }

    private void StaysUntilPlayniteSaysItStopped(SteppedWaits waits, CurtainKind kind)
    {
        Pass(waits, TimeSpan.FromSeconds(SlowNotice));
        _screen.ShouldNotContain("timeout");
        _service.IsActive.ShouldBeTrue("Playnite still shows the game running");
        _view!.Kind.ShouldBe(kind);

        Notice("stopped");
        Pass(waits, CurtainService.RunningScreenFade + TimeSpan.FromSeconds(1));
        _screen[^1].ShouldBe("hide");
        _screen.ShouldNotContain("timeout");
    }

    private void Pass(SteppedWaits waits, TimeSpan time)
    {
        for (TimeSpan passed = TimeSpan.Zero; passed < time; passed += CurtainService.ReadInterval)
        {
            waits.Advance(CurtainService.ReadInterval.TotalSeconds);
            _service.Tick();
        }
    }
}
