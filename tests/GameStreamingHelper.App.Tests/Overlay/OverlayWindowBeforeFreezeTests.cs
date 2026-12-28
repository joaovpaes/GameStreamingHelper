using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Overlay;

/// <summary>D-OVERLAY-JOGO-SEM-FOCO (addendum 6 of ADR 0029): the window opens, unseen, while the game still draws, and
/// the game is frozen a moment later, so a screen with a variable rate is no longer held at the pace of the stopped game.</summary>
public sealed class OverlayWindowBeforeFreezeTests : OverlayHostTest
{
    private static readonly TimeSpan _stay = TimeSpan.FromMilliseconds(50);

    private void OpenWindowFirst()
    {
        Host.Open();
        Clock.Advance(_stay);
    }

    [Fact]
    public void The_window_opens_unseen_the_game_freezes_and_only_then_the_panel_comes_in()
    {
        Start(windowFirst: true);

        OpenWindowFirst();

        Journal.ShouldBe(["read:game-front", "unlock-key", "surface:open:hidden", "freeze:200", "picture", "surface:cover-with", "surface:reveal", "focus:overlay"]);
        Host.IsOpen.ShouldBeTrue();
        Surface.View!.GameFrozen.ShouldBeTrue();
    }

    [Fact]
    public void The_game_runs_until_Windows_had_time_to_see_the_window()
    {
        Start(windowFirst: true);

        Host.Open();
        Clock.Advance(_stay - TimeSpan.FromMilliseconds(1));

        Journal.ShouldBe(["read:game-front", "unlock-key", "surface:open:hidden"]);
        Host.IsOpen.ShouldBeTrue();
    }

    [Fact]
    public void Switched_off_the_order_is_the_one_of_before()
    {
        Start();

        Host.Open();

        Journal.ShouldBe(["read:game-front", "unlock-key", "freeze:200", "picture", "surface:open:focus", "focus:overlay"]);
    }

    [Fact]
    public void Closed_during_the_wait_the_game_is_never_frozen_and_the_window_goes_away()
    {
        Start(windowFirst: true);
        Host.Open();

        Host.Close();

        Journal.ShouldBe(["read:game-front", "unlock-key", "surface:open:hidden", "surface:close"]);
        Services.Pause.IsPaused.ShouldBeFalse();
        Host.IsOpen.ShouldBeFalse();
        Clock.Advance(TimeSpan.FromSeconds(1));
        Journal.ShouldNotContain("freeze:200");
    }

    [Fact]
    public void Closed_while_the_game_freezes_it_runs_again_and_the_window_goes_away()
    {
        Start(windowFirst: true);
        var hold = Services.PausedStore.Hold = new TaskCompletionSource();
        OpenWindowFirst();

        Host.Close();
        hold.SetResult();

        Eventually(() => !Services.Pause.IsPaused && Journal.Contains("unfreeze:200"));
        Journal.ShouldContain("surface:close");
        Journal.ShouldNotContain("surface:reveal");
        Host.IsOpen.ShouldBeFalse();
    }

    [Fact]
    public void A_pause_that_fails_still_shows_the_overlay_with_the_note_and_no_picture()
    {
        Start(windowFirst: true);
        Services.Pauser.FreezeResult = ProcessPauseResult.Failed;

        OpenWindowFirst();

        Journal.ShouldBe(["read:game-front", "unlock-key", "surface:open:hidden", "freeze:200", "surface:reveal", "focus:overlay"]);
        Surface.View!.Note.ShouldBe("Overlay.Note.NotPausedFailed");
    }

    [Fact]
    public void A_slow_pause_shows_the_overlay_at_its_limit_with_the_note()
    {
        Start(windowFirst: true);
        Services.PausedStore.Hold = new TaskCompletionSource();
        OpenWindowFirst();

        Clock.Advance(TimeSpan.FromMilliseconds(300));

        Journal.ShouldBe(["read:game-front", "unlock-key", "surface:open:hidden", "surface:reveal", "focus:overlay"]);
        Surface.View!.Note.ShouldBe("Overlay.Note.NotPausedSlow");
    }

    [Fact]
    public void Over_Playnite_nothing_waits()
    {
        // No game in front: there is no stopped picture to let go of, and the wait would only make the overlay late.
        Start(playniteLauncher: true, windowFirst: true);
        ProcessIdentity playnite = Env.Start(400, "Playnite.FullscreenApp", Game.StartedAt);
        Env.Focus(playnite);
        Desktop.ForegroundProcessId = playnite.Id;

        Host.Open();

        Journal.ShouldNotContain("surface:open:hidden");
        Journal.ShouldContain("surface:open:focus");
    }

    [Fact]
    public void Over_a_game_never_paused_nothing_waits()
    {
        Start(exceptGame: true, windowFirst: true);

        Host.Open();

        Journal.ShouldNotContain("surface:open:hidden");
        Journal.ShouldContain("surface:open:focus");
    }

    [Fact]
    public void Over_an_administrator_game_the_one_run_goes_on_as_it_was()
    {
        Start(windowFirst: true);
        Env.FocusElevated(Game);

        Host.Open();
        Eventually(() => Journal.Contains("surface:reveal"));

        Journal.ShouldContain("task:SuspendAndFocus:200:777");
        Journal.Count(line => line == "surface:open:hidden").ShouldBe(1);
    }

    [Fact]
    public void Without_taking_the_focus_the_window_still_opens_first_and_asks_for_nothing()
    {
        Start(takeFocus: false, windowFirst: true);

        OpenWindowFirst();

        Journal.ShouldBe(["read:game-front", "surface:open:hidden", "freeze:200", "picture", "surface:cover-with", "surface:reveal"]);
    }

    [Fact]
    public void Buttons_work_once_the_panel_is_in()
    {
        Start(windowFirst: true);
        OpenWindowFirst();

        Press(GamepadButtons.B);

        Host.IsOpen.ShouldBeFalse();
    }

    [Fact]
    public void The_log_tells_how_long_the_window_was_there_before_the_freeze()
    {
        Start(windowFirst: true);

        OpenWindowFirst();

        Logged("open steps: prepare-ms=0; unlock-ms=0; unseen-ms=50; freeze-ms=0; picture-ms=0;").ShouldBeTrue();
    }
}
