using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Pause;

/// <summary>D-JOGO-ERRADO-NA-ABERTURA: a program in the game's folder opens the game from another folder and stays open with
/// its own window. Playnite may record that program, or a copy of the game without a window; the game is the full-screen
/// program it started.</summary>
public sealed partial class PauseTargetResolverTests
{
    private const int Starter = 700;
    private const int Started = 710;

    private void OpenThroughAStarter(bool starterFillsTheScreen = false, bool gameFillsTheScreen = true)
    {
        _source.Text = Record();
        _search.InFolder.Add(Game(Starter, "delta-launcher"));
        _search.Descendants[Starter] = [Game(Started, "delta-shipping")];
        Fill(Starter, starterFillsTheScreen);
        Fill(Started, gameFillsTheScreen);
    }

    private void Fill(int process, bool fills = true)
    {
        if (fills)
        {
            _coverage.Covering.Add(process * 10);
        }
    }

    [Fact]
    public void A_copy_of_the_game_without_a_window_still_leads_to_the_game()
    {
        OpenThroughAStarter();
        _lookup.Running[4321] = "delta-shipping";
        _search.ById[4321] = Windowless(4321, "delta-shipping");

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.Source.ShouldBe(PauseTargetSources.Tree);
        result.Game!.Process.Id.ShouldBe(Started);
        result.Game.Window.ShouldBe(Started * 10);
        result.Refused.ShouldBeNull();
    }

    [Fact]
    public void So_does_a_copy_that_is_already_gone()
    {
        OpenThroughAStarter();

        _resolver.Resolve(_settings)!.Game!.Process.Id.ShouldBe(Started);
    }

    [Fact]
    public void So_does_the_starter_itself_when_Playnite_records_it()
    {
        OpenThroughAStarter();
        _lookup.Running[4321] = "delta-launcher";
        _search.ById[4321] = Game(4321, "delta-launcher");
        _search.Descendants[4321] = _search.Descendants[Starter];

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.Source.ShouldBe(PauseTargetSources.Tree);
        result.Game!.Process.Id.ShouldBe(Started);
    }

    [Fact]
    public void A_full_screen_game_keeps_being_the_game_whatever_it_opened()
    {
        OpenThroughAStarter(starterFillsTheScreen: true);

        _resolver.Resolve(_settings)!.Game!.Process.Id.ShouldBe(Starter);
        _search.DescendantSearches.ShouldNotContain(Starter);
    }

    [Fact]
    public void A_small_window_does_not_take_the_place_of_who_opened_it()
    {
        // A game in a window that opened the browser.
        OpenThroughAStarter(gameFillsTheScreen: false);

        _resolver.Resolve(_settings)!.Game!.Process.Id.ShouldBe(Starter);
    }

    [Fact]
    public void Two_full_screen_programs_are_not_guessed()
    {
        OpenThroughAStarter();
        _search.Descendants[Starter] = [Game(Started, "delta-shipping"), Game(711, "other")];
        Fill(711);

        _resolver.Resolve(_settings)!.Game!.Process.Id.ShouldBe(Starter);
    }

    [Theory]
    [InlineData("EasyAntiCheat")]
    [InlineData("Playnite.FullscreenApp")]
    [InlineData("steamwebhelper")]
    public void What_may_not_be_the_game_does_not_take_its_place(string name)
    {
        OpenThroughAStarter();
        _search.Descendants[Starter] = [Game(Started, name)];

        _resolver.Resolve(_settings)!.Game!.Process.Id.ShouldBe(Starter);
    }

    [Fact]
    public void A_program_older_than_the_starter_was_not_started_by_it()
    {
        // Windows gives the number of a program that ended to another one.
        OpenThroughAStarter();
        FoundProcess older = Game(Started, "delta-shipping");
        _search.Descendants[Starter] = [older with { Process = new ProcessIdentity(Started, "delta-shipping", older.Process.StartedAt.AddHours(-1)) }];

        _resolver.Resolve(_settings)!.Game!.Process.Id.ShouldBe(Starter);
    }

    [Fact]
    public void A_store_in_the_folder_gives_way_to_the_game_it_opened()
    {
        OpenThroughAStarter();
        _search.InFolder.Clear();
        _search.InFolder.Add(Game(Starter, "steam"));

        PauseTargetResult? result = _resolver.Resolve(_settings);

        result!.OnlyStores.ShouldBeFalse();
        result.Game!.Process.Id.ShouldBe(Started);
    }

    [Fact]
    public void The_game_found_while_the_combo_is_held_is_the_one_that_was_started()
    {
        OpenThroughAStarter();
        _search.ById[Started] = Game(Started, "delta-shipping");
        _resolver.Prepare(_settings);

        PauseTargetResult? result = _resolver.Resolve(_settings, usePrepared: true);

        result!.Prepared.ShouldBeTrue();
        result.Game!.Process.Id.ShouldBe(Started);
    }
}
