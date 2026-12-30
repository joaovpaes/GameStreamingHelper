using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Transitions;
using GameStreamingHelper.Domain.Transitions;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Transitions;

/// <summary>D-CORTINA-PISCA-APOS-AJUSTE: a game held by the overlay for some seconds does not answer Windows, which hides its window
/// and shows a copy of its own (from <c>dwm</c>) until the game answers again. The window went, but the game did not end.</summary>
public sealed class CurtainFrozenGameTests : CurtainServiceTest
{
    [Fact]
    public void A_game_that_answers_again_after_the_copy_of_Windows_is_not_covered()
    {
        CopyInFront();
        int drawn = _screen.Count;

        _windowGone!();
        _service.NeedsTick.ShouldBeTrue("the app must look again");
        _service.IsActive.ShouldBeFalse();
        _env.Focus(_game);
        _service.Tick();

        _screen.Count.ShouldBe(drawn, "no curtain at all");
        _service.NeedsTick.ShouldBeFalse();
        _live.Current.Game.Window!.GoneAt.ShouldBeNull();
        _watches.ShouldBe(["watch:Charlie:2000"], "the same window is still watched");
        _log.Lines(DiagnosticEvents.CurtainGameGone).ShouldBe(["the game does not answer yet; in front: dwm", "the game answers again"]);
    }

    [Fact]
    public void A_moment_with_nothing_in_front_before_the_game_comes_back_is_still_the_same_wait()
    {
        CopyInFront();
        _windowGone!();

        _env.Foreground = ForegroundWindow.Nothing;
        _service.Tick();
        _service.IsActive.ShouldBeFalse();
        _env.Focus(_game);
        _service.Tick();

        _service.IsActive.ShouldBeFalse();
        _service.NeedsTick.ShouldBeFalse();
    }

    [Fact]
    public void The_game_that_ends_later_is_covered_as_always()
    {
        CopyInFront();
        _windowGone!();
        _env.Focus(_game);
        _service.Tick();

        _env.Focus(_playnite);
        _windowGone!();

        _view!.Kind.ShouldBe(CurtainKind.GameEnded);
        _service.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void A_game_that_ends_behind_the_copy_is_covered_the_moment_its_window_is_destroyed()
    {
        CopyInFront();
        _windowGone!();

        _windowGone!();

        _view!.Kind.ShouldBe(CurtainKind.GameEnded);
        _service.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Playnite_in_front_ends_the_wait()
    {
        CopyInFront();
        _windowGone!();

        _env.Focus(_playnite);
        _service.Tick();

        _view!.Kind.ShouldBe(CurtainKind.GameEnded);
        _service.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void A_game_that_never_answers_is_covered_after_the_limit()
    {
        var left = new List<string>();
        _service.GameLeftAlone += process => left.Add(process.Name);
        CopyInFront();
        _windowGone!();

        _time.Now += CurtainService.FrozenGameGrace - TimeSpan.FromMilliseconds(1);
        _service.Tick();
        _service.IsActive.ShouldBeFalse();
        left.ShouldBeEmpty();
        _time.Now += TimeSpan.FromMilliseconds(1);
        _service.Tick();

        _view!.Kind.ShouldBe(CurtainKind.GameEnded);
        left.ShouldBe(["Charlie"], "a game stuck on its way out is still followed (CE1)");
    }

    [Theory]
    [InlineData("a close request")]
    [InlineData("the end of the stream")]
    [InlineData("Playnite saying it stopped")]
    public void Whatever_else_happens_to_the_game_ends_the_wait(string what)
    {
        CopyInFront();
        _windowGone!();

        switch (what)
        {
            case "a close request":
                _service.CloseStarted("Delta");
                _service.CloseSettled(gone: false);
                break;
            case "the end of the stream":
                _service.StreamEnded();
                break;
            default:
                Notice("stopped");
                _view!.Kind.ShouldBe(CurtainKind.GameEnded);
                return;
        }

        _service.NeedsTick.ShouldBeFalse();
        _time.Now += CurtainService.FrozenGameGrace;
        _service.Tick();
        _service.IsActive.ShouldBeFalse();
    }

    private void CopyInFront()
    {
        GameInFrontAfterStart();
        _env.Focus(_env.Start(900, "dwm", _start));
    }
}
