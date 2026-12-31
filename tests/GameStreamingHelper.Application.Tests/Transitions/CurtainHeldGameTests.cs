using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Transitions;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Transitions;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Transitions;

/// <summary>D-CORTINA-COM-OVERLAY-ABERTO: Windows hides the window of a game the overlay holds, with the overlay still open. A
/// held game cannot end by itself, so the curtain waits for the overlay to let it go.</summary>
public sealed class CurtainHeldGameTests : CurtainServiceTest
{
    private readonly List<string> _left = [];

    [Fact]
    public void The_window_that_goes_with_the_overlay_open_brings_no_curtain()
    {
        _service.GameLeftAlone += process => _left.Add(process.Name);
        HeldBehindTheOverlay();
        int drawn = _screen.Count;

        _windowGone!();
        for (int i = 0; i < 240; i++)
        {
            _time.Now += TimeSpan.FromSeconds(0.25);
            _service.Tick();
        }

        _screen.Count.ShouldBe(drawn, "a minute with the overlay open");
        _service.IsActive.ShouldBeFalse();
        _live.Current.Game.Window!.GoneAt.ShouldBeNull();
        _left.ShouldBeEmpty("nobody may offer to end a game that is only held");
        _log.Lines(DiagnosticEvents.CurtainGameGone).ShouldBe(["the overlay holds the game: its window is hidden until it is let go"]);
    }

    [Fact]
    public void The_game_that_is_let_go_and_comes_back_is_still_watched()
    {
        HeldBehindTheOverlay();
        _windowGone!();

        LetGo(windowBack: true);
        _env.Focus(_game);
        _service.Tick();

        _service.NeedsTick.ShouldBeFalse();
        _service.IsActive.ShouldBeFalse();
        _watches.ShouldBe(["watch:Charlie:2000"], "the same window is still watched");
        _env.Focus(_playnite);
        _windowGone!();
        _view!.Kind.ShouldBe(CurtainKind.GameEnded, "the game that ends later is covered as always");
    }

    [Theory]
    [InlineData("Playnite.FullscreenApp")]
    [InlineData("Echo")]
    [InlineData("dwm")]
    [InlineData(null)]
    public void The_game_may_come_back_behind_another_window(string? front)
    {
        HeldBehindTheOverlay();
        _windowGone!();

        LetGo(windowBack: false);
        _env.Foreground = front is null
            ? ForegroundWindow.Nothing
            : new ForegroundWindow(ForegroundStatus.Found, new ProcessIdentity(910, front, _start), 9100);
        _service.Tick();
        _service.IsActive.ShouldBeFalse("it had no time to answer yet");
        _env.WithoutWindow.Clear();
        _time.Now += CurtainService.FrozenGameGrace;
        _service.Tick();

        _service.IsActive.ShouldBeFalse();
        _service.NeedsTick.ShouldBeFalse();
    }

    [Fact]
    public void The_time_to_come_back_starts_when_the_overlay_lets_the_game_go()
    {
        _service.GameLeftAlone += process => _left.Add(process.Name);
        HeldBehindTheOverlay();
        _windowGone!();
        _time.Now += TimeSpan.FromMinutes(5);
        _service.Tick();

        LetGo(windowBack: false);
        _env.Focus(_playnite);
        _time.Now += CurtainService.FrozenGameGrace - TimeSpan.FromMilliseconds(1);
        _service.Tick();
        _service.IsActive.ShouldBeFalse();
        _time.Now += TimeSpan.FromMilliseconds(1);
        _service.Tick();

        _view!.Kind.ShouldBe(CurtainKind.GameEnded, "it never came back: it did end");
        _left.ShouldBe(["Charlie"]);
    }

    [Fact]
    public void A_second_event_during_the_wait_decides_nothing()
    {
        HeldBehindTheOverlay();
        _windowGone!();
        _windowGone!();
        _service.IsActive.ShouldBeFalse();

        LetGo(windowBack: false);
        _env.Focus(_playnite);
        _windowGone!();

        _service.IsActive.ShouldBeFalse();
        _service.NeedsTick.ShouldBeTrue();
    }

    [Fact]
    public void Closing_the_game_from_the_overlay_ends_the_wait()
    {
        HeldBehindTheOverlay();
        _windowGone!();

        LetGo(windowBack: true);
        _service.CloseStarted("Delta");

        _view!.Kind.ShouldBe(CurtainKind.Close);
        _time.Now += CurtainService.FrozenGameGrace;
        _service.Tick();
        _view!.Kind.ShouldBe(CurtainKind.Close);
    }

    [Fact]
    public void Playnite_held_with_the_game_did_not_leave_the_stream()
    {
        WatchingPlaynite();
        _held = true;

        PlayniteCloses();

        _service.IsActive.ShouldBeFalse();
    }

    private void HeldBehindTheOverlay()
    {
        GameInFrontAfterStart();
        _held = true;
        _env.WithoutWindow.Add(_game.Id);
        _env.Focus(_env.Start(900, "GameStreamingHelper", _start));
    }

    private void LetGo(bool windowBack)
    {
        _held = false;
        if (windowBack)
        {
            _env.WithoutWindow.Clear();
        }
    }
}
