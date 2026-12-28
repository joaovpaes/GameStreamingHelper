using GameStreamingHelper.Application.Pause;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Pause;

/// <summary>D-PAUSA-PROGRAMA-DE-LOJA: a store's program Playnite opened on the way to the game is told apart from the game.
/// Closing may still act on it (it is how the person leaves an opening that got stuck); the pause never does.</summary>
public sealed partial class PauseTargetResolverTests
{
    [Theory]
    [InlineData("gamingservicesui")]
    [InlineData("Battle.net")]
    [InlineData("steamwebhelper")]
    [InlineData("STEAM")]
    public void A_store_alone_is_marked_as_one(string store)
    {
        _source.Text = Record();
        _search.Descendants[4321] = [Game(778, store)];

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.OnlyStores.ShouldBeTrue();
        result.Source.ShouldBe(PauseTargetSources.Tree);
        result.Game!.Process.Id.ShouldBe(778);
    }

    [Fact]
    public void Two_stores_and_no_game_are_marked_too_and_not_guessed()
    {
        _source.Text = Record();
        _search.Descendants[4321] = [Game(778, "Battle.net"), Game(779, "gamingservicesui")];

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.OnlyStores.ShouldBeTrue();
        result.Game.ShouldBeNull();
        result.Refused.ShouldBe(new PauseOutcome(PauseResult.AmbiguousTarget));
    }

    [Fact]
    public void The_game_is_found_with_its_store_still_open()
    {
        _source.Text = Record();
        _search.InFolder.Add(Game(777));
        _search.Descendants[4321] = [Game(778, "gamingservicesui")];

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.OnlyStores.ShouldBeFalse();
        result.Refused.ShouldBeNull();
        result.Game!.Process.Id.ShouldBe(777);
    }

    [Fact]
    public void A_store_with_the_windowless_starter_of_the_game_is_still_only_a_store()
    {
        // Seen on 2026-12-27: Playnite records the Xbox starter, which has no window, and the Xbox program is what it opened.
        _source.Text = Record();
        _lookup.Running[4321] = "delta-launcher";
        _search.ById[4321] = Windowless(4321);
        _search.Descendants[4321] = [Game(778, "gamingservicesui")];

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.OnlyStores.ShouldBeTrue();
        result.Game!.Process.Id.ShouldBe(778);
    }

    [Fact]
    public void A_store_Playnite_recorded_as_the_game_leads_to_the_game()
    {
        _source.Text = Record();
        _lookup.Running[4321] = "steam";
        _search.ById[4321] = Game(4321, "steam");
        _search.Descendants[4321] = [Game(999, "delta-shipping"), Game(998, "steamwebhelper")];

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.OnlyStores.ShouldBeFalse();
        result.Source.ShouldBe(PauseTargetSources.Tree);
        result.Game!.Process.Id.ShouldBe(999);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void A_store_recorded_as_the_game_with_no_game_yet_is_marked(bool window, bool elevated)
    {
        _source.Text = Record();
        _lookup.Running[4321] = "RiotClientServices";
        _search.ById[4321] = Game(4321, "RiotClientServices", elevated) with { Window = window ? 43210 : 0 };

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.OnlyStores.ShouldBeTrue();
        result.Source.ShouldBe(PauseTargetSources.Extension);
        result.Game!.Process.Id.ShouldBe(4321);
    }

    [Theory]
    [InlineData(true, 4321)]
    [InlineData(false, 998)]
    public void Of_two_stores_the_recorded_one_counts_while_it_has_a_window(bool window, int expected)
    {
        _source.Text = Record();
        _lookup.Running[4321] = "steam";
        _search.ById[4321] = Game(4321, "steam") with { Window = window ? 43210 : 0 };
        _search.Descendants[4321] = [Game(998, "steamwebhelper")];

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.OnlyStores.ShouldBeTrue();
        result.Game!.Process.Id.ShouldBe(expected);
    }

    [Fact]
    public void A_store_found_while_the_combo_is_held_does_not_hide_the_game_that_comes_next()
    {
        _source.Text = Record();
        FoundProcess store = Game(778, "gamingservicesui");
        _search.InFolder.Add(store);
        _search.ById[778] = store;
        _resolver.Prepare(_settings);
        _search.InFolder.Add(Game(777));

        PauseTargetResult? result = _resolver.Resolve(_settings, usePrepared: true);

        result!.Prepared.ShouldBeFalse();
        result.Game!.Process.Id.ShouldBe(777);
    }

    [Fact]
    public void A_name_that_games_also_use_is_still_a_game()
    {
        // "Launcher" is Rockstar's, and of many games too: the name alone does not make it a store.
        _source.Text = Record();
        _search.InFolder.Add(Game(777, "Launcher"));

        _resolver.Resolve(_settings)!.OnlyStores.ShouldBeFalse();
    }
}
