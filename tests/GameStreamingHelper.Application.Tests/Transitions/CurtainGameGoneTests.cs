using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Transitions;

/// <summary>When the app is told that a game is gone and the stream goes on: the resolution of the stream is looked at then
/// (D-TELA-VOLTA-APOS-JOGO).</summary>
public sealed class CurtainGameGoneTests : CurtainServiceTest
{
    private int _told;

    public CurtainGameGoneTests() => _service.GameGone += () => _told++;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Playnite_saying_the_game_stopped_tells_it_with_or_without_a_curtain(bool curtain)
    {
        Connect(new() { Show = curtain });

        Notice("starting");
        _told.ShouldBe(0);
        Notice("stopped");

        _told.ShouldBe(1);
    }

    [Fact]
    public void Without_a_stream_nothing_is_told()
    {
        Notice("stopped");
        _service.CloseSettled(gone: true);

        _told.ShouldBe(0);
    }

    // Playnite says "stopped" too early for some games of the Xbox store: the one that counts is the real end.
    [Fact]
    public void A_game_still_in_front_is_told_only_when_its_window_goes()
    {
        GameInFrontAfterStart();
        Notice("stopped");
        _told.ShouldBe(0);

        _env.Focus(_playnite);
        _windowGone!();

        _told.ShouldBe(1);
    }

    // A game that restarts, or hides a window, is not over while Playnite follows it.
    [Fact]
    public void A_window_that_goes_waits_for_Playnite_to_say_the_game_stopped()
    {
        GameInFrontAfterStart();
        _env.Focus(_playnite);
        _windowGone!();
        _told.ShouldBe(0);

        Notice("stopped");

        _told.ShouldBe(1);
    }

    // At once, still under the curtain: Playnite only says "stopped" some seconds later.
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void A_game_the_app_closed_is_told_when_it_is_really_gone(bool gone, int expected)
    {
        GameInFrontAfterStart();
        _service.CloseStarted("Delta");

        _service.CloseSettled(gone, stillClosing: !gone);

        _told.ShouldBe(expected);
    }

    // The screen goes back to the person's own mode in a moment: changing it twice would only blink.
    [Fact]
    public void Ending_the_session_tells_nothing()
    {
        GameInFrontAfterStart();
        _service.EndSessionStage(EndSessionStage.ClosingGame);
        _env.Focus(_playnite);

        Notice("stopped");
        _service.CloseSettled(gone: true);
        _service.EndSessionFinished(EndSessionResult.Ended);

        _told.ShouldBe(0);
    }

    [Fact]
    public void An_ending_that_stopped_after_the_game_closed_tells_it()
    {
        GameInFrontAfterStart();
        _service.EndSessionStage(EndSessionStage.ClosingGame);
        _env.Focus(_playnite);
        Notice("stopped");

        _service.EndSessionFinished(EndSessionResult.PlayniteStillOpen);

        _told.ShouldBe(1);
    }

    [Fact]
    public void An_ending_that_stopped_with_the_game_open_tells_nothing()
    {
        GameInFrontAfterStart();
        _service.EndSessionStage(EndSessionStage.ClosingGame);

        _service.EndSessionFinished(EndSessionResult.GameStillOpen);

        _told.ShouldBe(0);
    }
}
