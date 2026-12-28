using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Pause;

/// <summary>D-PAUSA-PROGRAMA-DE-LOJA: the overlay opened with a store's program around does not freeze it.</summary>
public sealed class GamePauseStoreTests : GamePauseServiceTest
{
    [Theory]
    [InlineData("Battle.net")]
    [InlineData("gamingservicesui")]
    public async Task A_store_that_Playnite_opened_is_not_frozen(string store)
    {
        _env.StartWindowedChild(_playnite, 400, store, _sessionStart.AddMinutes(3));
        _env.Focus(_playnite);

        (await PauseAsync()).ShouldBe(PauseResult.Protected);

        _pauser.Calls.ShouldBeEmpty();
        _paused.Content.ShouldBeNull();
        _log.Lines(DiagnosticEvents.PauseSkipped).ShouldBe(["not paused: 'Playnite.FullscreenApp' is the launcher and started no game with a window"]);
    }

    [Fact]
    public async Task A_store_that_runs_as_administrator_is_not_frozen_either()
    {
        ProcessIdentity store = _env.Start(400, "EADesktop", _sessionStart.AddMinutes(3));
        _env.ElevatedChildren[_playnite.Id] = [new(store, 4000)];
        _env.AllowTask();
        _env.Focus(_playnite);

        (await PauseAsync()).ShouldBe(PauseResult.Protected);

        _env.Calls.ShouldNotContain(call => call.StartsWith("task", StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_game_is_frozen_with_its_store_still_open()
    {
        _env.StartWindowedChild(_playnite, 400, "Battle.net", _sessionStart.AddMinutes(3));
        _env.StartWindowedChild(_playnite, 500, "echo-shipping", _sessionStart.AddMinutes(4));
        _env.Focus(_playnite);

        (await PauseAsync()).ShouldBe(PauseResult.Paused);

        _pauser.Calls.ShouldBe(["suspend:500"]);
    }

    [Fact]
    public async Task A_store_in_front_is_not_frozen_and_the_log_says_why()
    {
        _env.Focus(_env.Start(400, "XboxPcApp", _sessionStart.AddMinutes(3)));

        PauseOutcome outcome = await _service.PauseWithDetailAsync(_env.Foreground, Token);

        outcome.ShouldBe(new PauseOutcome(PauseResult.Protected, "a store's program"));
        _pauser.Calls.ShouldBeEmpty();
        _log.Lines(DiagnosticEvents.PauseSkipped).ShouldBe(["not paused: 'XboxPcApp' is a store's program, not the game"]);
    }
}
