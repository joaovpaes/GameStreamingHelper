using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Pause;

/// <summary>D-PAUSA-PROGRAMA-DE-LOJA: the overlay opened while a game Playnite knows is still being opened by its store.</summary>
public sealed class GamePauseStoreTargetTests : GamePauseServiceTargetTest
{
    public GamePauseStoreTargetTests()
    {
        // The game Playnite points at has no window of its own yet; what is on screen is the store.
        _search.ById[200] = new FoundProcess(_game, 0, Elevated: false);
        ProcessIdentity store = _env.Start(400, "gamingservicesui", _sessionStart.AddMinutes(1));
        _search.InFolder.Add(new FoundProcess(store, 4000, Elevated: false));
    }

    [Fact]
    public async Task Neither_the_store_nor_the_starter_of_the_game_is_frozen()
    {
        // The case of 2026-12-27: Playnite in front, the game on its way.
        _env.Focus(_playnite);

        (await PauseAsync()).ShouldBe(new PauseOutcome(PauseResult.Protected, "the launcher started no game with a window", PauseTargetSources.Front));

        _pauser.Calls.ShouldBeEmpty();
        _paused.Content.ShouldBeNull();
        _log.Coded.Select(line => (line.Event, line.Message)).ShouldBe(
        [
            (DiagnosticEvents.PauseTarget, "target: the game Playnite points at is still in its store ('gamingservicesui'); the window in front decides"),
            (DiagnosticEvents.PauseSkipped, "not paused: 'Playnite.FullscreenApp' is the launcher and started no game with a window"),
        ]);
    }

    [Fact]
    public async Task Another_game_in_front_is_the_one_frozen()
    {
        // The case of 2026-12-23: a game was on screen, the store of the next one was frozen and the game went on.
        _env.Focus(_env.Start(500, "Echo", _sessionStart.AddMinutes(1)));

        (await PauseAsync()).ShouldBe(new PauseOutcome(PauseResult.Paused, Source: PauseTargetSources.Front));

        _pauser.Calls.ShouldBe(["suspend:500"]);
    }

    [Fact]
    public async Task A_store_found_while_the_combo_was_held_is_not_frozen_either()
    {
        _search.ById[400] = _search.InFolder[0];
        _env.Focus(_playnite);
        _targets.Prepare(_settings.Current);

        await PauseAsync();

        _pauser.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task Two_stores_are_not_frozen_and_do_not_hide_the_game_in_front()
    {
        _search.InFolder.Add(new FoundProcess(_env.Start(401, "XboxPcApp", _sessionStart.AddMinutes(1)), 4010, Elevated: false));
        _env.Focus(_env.Start(500, "Echo", _sessionStart.AddMinutes(1)));

        (await PauseAsync()).Result.ShouldBe(PauseResult.Paused);

        _pauser.Calls.ShouldBe(["suspend:500"]);
        _log.Lines(DiagnosticEvents.PauseTarget).ShouldBe(
            ["target: the game Playnite points at is still in its store ('more than one'); the window in front decides"]);
    }

    private Task<PauseOutcome> PauseAsync() => _service.PauseWithDetailAsync(_env.Foreground, Token);
}
