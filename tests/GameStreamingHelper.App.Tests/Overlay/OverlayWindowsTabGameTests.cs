using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Overlay;

/// <summary>X and Y on the game itself, on the Windows tab (D-JANELAS-FECHAR-JOGO, addendum 10 of ADR 0021): the overlay leaves
/// like in "Close the game", instead of staying open over the picture of a game that is gone.</summary>
public sealed class OverlayWindowsTabGameTests : OverlayHostTest
{
    private WindowsModel Windows => Surface.Model!.Windows!;

    private bool Asked => Env.Calls.Exists(call => call.StartsWith("closeWindow:200", StringComparison.Ordinal));

    private bool Ended => Env.Calls.Exists(call => call.StartsWith("kill", StringComparison.Ordinal));

    private CloseGameAlertView Alert => Services.CloseGameAlert!.Snapshot();

    /// <summary>Opens the Windows tab with the game, by itself on the list.</summary>
    /// <param name="exceptGame">The game is not frozen.</param>
    /// <param name="knownByPlaynite">Playnite points at the game.</param>
    private void OpenOnTheGame(bool exceptGame = false, bool knownByPlaynite = true, bool elevated = false)
    {
        Start(exceptGame, playniteLauncher: true);
        if (knownByPlaynite)
        {
            Services.Playnite.Record(@"D:\Games\Charlie");
            Services.Playnite.Search.InFolder.Add(new FoundProcess(Game, GameWindow, elevated));
        }

        Services.GameNames.Remember(Game.Name, "Delta");
        Show(Game, GameWindow, elevated);
        Host.Open();
        Step();
        Services.Pause.IsPaused.ShouldBe(!exceptGame);
        GoTo(OverlayScreen.Windows);
        Journal.Clear();
        Env.Calls.Clear();
    }

    private void AskAndConfirm(GamepadButtons button)
    {
        Press(button);
        Windows.Confirming.ShouldNotBeNull();
        Press(GamepadButtons.A);
    }

    /// <summary>The same with a game that is not frozen: what Playnite says is read in another thread, and only after the
    /// button is up, so that only one thread at a time moves the overlay.</summary>
    private void AskAndConfirmWithTheGameLookedFor(GamepadButtons button, Func<bool> done)
    {
        using var hold = new ManualResetEventSlim();
        Services.Playnite.Source.Hold = hold;
        AskAndConfirm(button);

        hold.Set();

        Eventually(done);
        Services.Playnite.Source.Hold = null;
    }

    [Theory]
    [InlineData(GamepadButtons.X)]
    [InlineData(GamepadButtons.Y)]
    public void The_game_stays_still_until_the_overlay_is_gone_and_only_then_it_is_closed(GamepadButtons button)
    {
        OpenOnTheGame();
        TaskCompletionSource wayOut = Surface.WayOut = new TaskCompletionSource();

        AskAndConfirm(button);
        Clock.Advance(TimeSpan.FromMilliseconds(600));

        Journal.ShouldBe(["surface:close"]);
        Services.Pause.IsPaused.ShouldBeTrue();
        (Asked || Ended).ShouldBeFalse();

        wayOut.SetResult();

        Host.IsOpen.ShouldBeFalse();
        Journal.ShouldBe(["surface:close", "unfreeze:200"]);
        (button == GamepadButtons.X ? Asked : Ended).ShouldBeTrue();
    }

    [Fact]
    public void X_brings_Playnite_back_and_the_alert_says_the_game_closed()
    {
        Env.Start(100, "Playnite.FullscreenApp", Game.StartedAt.AddSeconds(-30));
        OpenOnTheGame();
        Env.ClosesPolitely.Add(Game.Id);
        CloseGameAlertView? during = null;
        Env.OnCloseWindow = () => during = Alert;

        AskAndConfirm(GamepadButtons.X);

        Host.IsOpen.ShouldBeFalse();
        during!.Kind.ShouldBe(CloseGameAlertKind.Working);
        during.GameName.ShouldBe("Delta");
        Env.Calls.ShouldContain("closeWindow:200:2000");
        Env.Calls.ShouldContain("front:Playnite.FullscreenApp");
        Ended.ShouldBeFalse();
        Alert.Kind.ShouldBe(CloseGameAlertKind.Result);
        Alert.Result.ShouldBe(CloseGameResult.Closed);
        Alert.GameName.ShouldBe("Delta");
        Alert.FromOverlay.ShouldBeTrue();
    }

    [Fact]
    public void X_on_a_game_that_stays_says_so_and_never_ends_it_not_even_the_second_time()
    {
        OpenOnTheGame();

        AskAndConfirm(GamepadButtons.X);
        Alert.Result.ShouldBe(CloseGameResult.AwaitingConfirmation);

        Host.Open();
        Step();
        GoTo(OverlayScreen.Windows);
        AskAndConfirm(GamepadButtons.X);

        Env.Calls.Count(call => call == "closeWindow:200:2000").ShouldBe(2);
        Ended.ShouldBeFalse();
        Alert.Result.ShouldBe(CloseGameResult.AwaitingConfirmation);
    }

    /// <summary>What the alert tells the person to do has to work.</summary>
    [Fact]
    public void After_X_on_a_game_that_stays_Close_the_game_ends_it()
    {
        OpenOnTheGame();
        AskAndConfirm(GamepadButtons.X);

        Host.Open();
        Step();
        Choose(OverlayItem.CloseGame);
        Press(GamepadButtons.A);

        Env.Calls.ShouldContain("killTree:200");
        Alert.Result.ShouldBe(CloseGameResult.Forced);
    }

    [Fact]
    public void Y_ends_the_game_with_what_it_opened_and_brings_Playnite_back()
    {
        Env.Start(100, "Playnite.FullscreenApp", Game.StartedAt.AddSeconds(-30));
        OpenOnTheGame();

        AskAndConfirm(GamepadButtons.Y);

        Host.IsOpen.ShouldBeFalse();
        Env.Calls.ShouldContain("killTree:200");
        Env.Calls.ShouldContain("front:Playnite.FullscreenApp");
        Alert.Result.ShouldBe(CloseGameResult.Forced);
    }

    [Fact]
    public void Y_on_a_game_that_survives_is_told_by_the_alert()
    {
        OpenOnTheGame();
        Env.Unkillable.Add(Game.Id);

        AskAndConfirm(GamepadButtons.Y);

        Host.IsOpen.ShouldBeFalse();
        Services.Pause.IsPaused.ShouldBeFalse();
        Alert.Result.ShouldBe(CloseGameResult.ForceFailed);
    }

    /// <summary>The button is up before the overlay looks: it leaves within the frame of the press, and the rest of that frame is not
    /// for it.</summary>
    [Fact]
    public void A_quick_tap_leaves_at_once_and_the_list_is_not_read_for_an_overlay_on_its_way_out()
    {
        OpenOnTheGame();
        Press(GamepadButtons.X);
        TaskCompletionSource wayOut = Surface.WayOut = new TaskCompletionSource();
        Clock.Advance(TimeSpan.FromSeconds(3));
        int reads = Services.WindowList.Reads;

        Services.Gamepad.Tap = true;
        Services.Gamepad.Held = GamepadButtons.A;
        Frame.Fire();

        Journal.ShouldBe(["surface:close"]);
        Services.WindowList.Reads.ShouldBe(reads);
        wayOut.SetResult();
        Asked.ShouldBeTrue();
        Host.IsOpen.ShouldBeFalse();
    }

    /// <summary>A game the person took out of the pause, or whose 10 minutes of pause went by.</summary>
    [Fact]
    public void A_game_that_is_not_frozen_is_known_by_what_Playnite_says()
    {
        OpenOnTheGame(exceptGame: true);
        Env.ClosesPolitely.Add(Game.Id);

        AskAndConfirmWithTheGameLookedFor(GamepadButtons.X, () => Alert.Kind == CloseGameAlertKind.Result);

        Host.IsOpen.ShouldBeFalse();
        Alert.Result.ShouldBe(CloseGameResult.Closed);
        Env.Calls.ShouldContain("closeWindow:200:2000");
    }

    [Fact]
    public void A_program_nobody_says_is_the_game_leaves_the_overlay_open()
    {
        OpenOnTheGame(exceptGame: true, knownByPlaynite: false);

        AskAndConfirmWithTheGameLookedFor(GamepadButtons.X, () => Surface.View!.Note == "Overlay.Windows.Result.Requested");

        Host.IsOpen.ShouldBeTrue();
        Surface.View!.Busy.ShouldBeFalse();
    }

    [Fact]
    public void Without_the_close_game_service_it_works_as_for_any_other_window()
    {
        OpenOnTheGame();
        Services.CloseGame = null;

        AskAndConfirm(GamepadButtons.X);

        Journal.ShouldBe(["unfreeze:200"]);
        Asked.ShouldBeTrue();
        Host.IsOpen.ShouldBeTrue();
        Surface.View!.Note.ShouldBe("Overlay.Windows.Result.Requested");
    }

    [Theory]
    [InlineData(GamepadButtons.X)]
    [InlineData(GamepadButtons.Y)]
    public void The_stream_ending_with_the_button_still_down_closes_nothing(GamepadButtons button)
    {
        OpenOnTheGame();
        Press(button);
        Services.Gamepad.Held = GamepadButtons.A;
        Step();

        SessionStore.Content = null;
        Services.StreamEndCount++;
        Host.Close();
        Services.Gamepad.Held = GamepadButtons.None;
        Clock.Advance(TimeSpan.FromMilliseconds(200));

        (Asked || Ended).ShouldBeFalse();
        Services.Pause.IsPaused.ShouldBeFalse();
        Host.IsOpen.ShouldBeFalse();
    }

    [Theory]
    [InlineData(GamepadButtons.X)]
    [InlineData(GamepadButtons.Y)]
    public void One_that_is_cancelled_closes_nothing_and_the_next_opening_works(GamepadButtons button)
    {
        OpenOnTheGame();
        Services.Pauser.OnUnfreeze = () => throw new OperationCanceledException("stopped");

        AskAndConfirm(button);

        Host.IsOpen.ShouldBeFalse();
        (Asked || Ended).ShouldBeFalse();

        Services.Pauser.OnUnfreeze = null;
        Host.Open();
        Step();
        Surface.View!.Busy.ShouldBeFalse();
        Press(GamepadButtons.B);
        Host.IsOpen.ShouldBeFalse();
        Services.Pause.IsPaused.ShouldBeFalse();
    }

    /// <summary>Resuming a stream may find the game open since before it: X still asks it, as before, and nothing ends it.</summary>
    [Fact]
    public void A_game_open_before_the_stream_is_asked_and_never_ended()
    {
        ProcessIdentity old = Env.Start(500, "Echo", Game.StartedAt.AddHours(-2));
        Start(playniteLauncher: true);
        Services.Playnite.Record(@"D:\Games\Echo", old.Id);
        Services.Playnite.Search.InFolder.Add(new FoundProcess(old, 5000, Elevated: false));
        Env.Focus(old);
        Show(old, 5000);
        Services.Settings.Publish(Services.Settings.Current with
        {
            Controller = Services.Settings.Current.Controller with { CloseGame = new() { ForceWithoutConfirm = true } },
        });
        Host.Open();
        Step();
        GoTo(OverlayScreen.Windows);

        AskAndConfirmWithTheGameLookedFor(GamepadButtons.X, () => Alert.Kind == CloseGameAlertKind.Result);

        Host.IsOpen.ShouldBeFalse();
        Env.Calls.ShouldContain("closeWindow:500:5000");
        Ended.ShouldBeFalse();
        Alert.Result.ShouldBe(CloseGameResult.Protected);
    }
}
