using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.DesktopWindows;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Rescue;

/// <summary>What the screen of the rescue mode shows and answers (docs/adr/0027, decision of E13).</summary>
public sealed class RescueScreenTests
{
    private static readonly StuckProgram _game = Program(200, "Charlie", StuckReason.WasFrozen);
    private static readonly StuckProgram _store = Program(150, "Store", StuckReason.OpenedInTheStream);

    [Fact]
    public void It_offers_nothing_while_it_works()
    {
        var screen = new RescueScreen(isStreamWaiting: true);
        screen.Show(new RescueLine(RescueTask.TakeOver, RescueStatus.Done, "Ended"));
        screen.Show(new RescueLine(RescueTask.Frozen, RescueStatus.Working));
        screen.Show([_game]);

        screen.Heading.ShouldBe(RescueHeading.Working);
        screen.Choices.ShouldBeEmpty();
        screen.Selected.ShouldBeNull();
        screen.Press(NavInput.Confirm).ShouldBeNull();
        screen.Press(NavInput.Back).ShouldBeNull();
    }

    [Fact]
    public void In_a_stream_it_goes_on_to_Playnite_or_ends_the_stream()
    {
        var screen = Over(isStreamWaiting: true);

        screen.Heading.ShouldBe(RescueHeading.Back);
        ActionsOf(screen).ShouldBe([RescueAction.OpenPlaynite, RescueAction.Report, RescueAction.Leave]);
        screen.Press(NavInput.Confirm).ShouldBe(new RescueChoice(RescueAction.OpenPlaynite));
        screen.Press(NavInput.Back).ShouldBe(new RescueChoice(RescueAction.Leave));
    }

    [Fact]
    public void With_no_stream_there_is_no_Playnite_to_go_on_to_and_closing_is_at_hand()
    {
        var screen = Over(isStreamWaiting: false);
        screen.Show([_game]);

        ActionsOf(screen).ShouldBe([RescueAction.ClosePrograms, RescueAction.Report, RescueAction.Leave]);
        screen.Press(NavInput.Confirm).ShouldBe(new RescueChoice(RescueAction.Leave));
    }

    [Fact]
    public void The_choice_moves_and_stops_at_the_ends()
    {
        var screen = Over(isStreamWaiting: true);

        screen.Press(NavInput.Up).ShouldBeNull();
        screen.Selected!.Action.ShouldBe(RescueAction.OpenPlaynite);
        Down(screen, 3);
        screen.Selected!.Action.ShouldBe(RescueAction.Leave);
        screen.Press(NavInput.X).ShouldBeNull();
        screen.Press(NavInput.Confirm).ShouldBe(new RescueChoice(RescueAction.Leave));
        screen.Press(NavInput.Up).ShouldBeNull();
        screen.Selected!.Action.ShouldBe(RescueAction.Report);
    }

    [Fact]
    public void The_only_program_is_asked_about_at_once_and_closed_after_a_yes()
    {
        var screen = Over(isStreamWaiting: true);
        screen.Show([_game]);
        ActionsOf(screen).ShouldBe([RescueAction.OpenPlaynite, RescueAction.ClosePrograms, RescueAction.Report, RescueAction.Leave]);

        Down(screen, 1);
        screen.Press(NavInput.Confirm).ShouldBeNull();

        screen.Asked.ShouldBe(_game);
        screen.Choices.ShouldBe([new RescueChoice(RescueAction.CloseProgram, _game), new RescueChoice(RescueAction.Back)]);
        screen.Press(NavInput.Confirm).ShouldBe(new RescueChoice(RescueAction.CloseProgram, _game));
        screen.Asked.ShouldBeNull();
    }

    [Fact]
    public void Of_several_the_person_picks_one()
    {
        var screen = Over(isStreamWaiting: false);
        screen.Show([_game, _store]);

        screen.Choose(new RescueChoice(RescueAction.ClosePrograms)).ShouldBeNull();
        screen.IsChoosing.ShouldBeTrue();
        screen.Choices.ShouldBe(
            [new RescueChoice(RescueAction.ChooseProgram, _game), new RescueChoice(RescueAction.ChooseProgram, _store), new RescueChoice(RescueAction.Back)]);
        Down(screen, 1);
        screen.Press(NavInput.Confirm).ShouldBeNull();
        screen.Press(NavInput.Confirm).ShouldBe(new RescueChoice(RescueAction.CloseProgram, _store));
    }

    [Fact]
    public void Back_goes_to_the_first_choices_and_only_from_there_leaves()
    {
        var screen = Over(isStreamWaiting: false);
        screen.Show([_game, _store]);
        screen.Choose(new RescueChoice(RescueAction.ClosePrograms)).ShouldBeNull();
        screen.Press(NavInput.Confirm).ShouldBeNull();
        screen.Asked.ShouldNotBeNull();

        screen.Press(NavInput.Back).ShouldBeNull();

        screen.Asked.ShouldBeNull();
        ActionsOf(screen).ShouldBe([RescueAction.ClosePrograms, RescueAction.Report, RescueAction.Leave]);
        screen.Press(NavInput.Back).ShouldBe(new RescueChoice(RescueAction.Leave));
    }

    [Fact]
    public void The_selected_program_is_followed_when_its_title_or_the_list_changes()
    {
        var screen = Over(isStreamWaiting: false);
        screen.Show([_game, _store]);
        screen.Choose(new RescueChoice(RescueAction.ClosePrograms)).ShouldBeNull();
        Down(screen, 1);

        screen.Show([Program(300, "New", StuckReason.NotResponding), _game, _store with { Window = _store.Window with { Title = "Store · 10%" } }]);

        screen.Selected!.Program!.Window.Title.ShouldBe("Store · 10%");
    }

    [Fact]
    public void With_nothing_left_to_close_the_list_goes_away_but_not_a_question()
    {
        var screen = Over(isStreamWaiting: false);
        screen.Show([_game, _store]);
        screen.Choose(new RescueChoice(RescueAction.ClosePrograms)).ShouldBeNull();
        screen.Show([]);
        ActionsOf(screen).ShouldBe([RescueAction.Report, RescueAction.Leave]);

        screen.Show([_game]);
        screen.Choose(new RescueChoice(RescueAction.ClosePrograms)).ShouldBeNull();
        screen.Show([]);
        screen.Asked.ShouldBe(_game);
    }

    [Fact]
    public void Only_as_many_programs_as_fit_are_shown()
    {
        var screen = Over(isStreamWaiting: false);
        screen.Show([.. Enumerable.Range(1, 9).Select(id => Program(id, "P" + id, StuckReason.OpenedInTheStream))]);

        screen.Programs.Count.ShouldBe(RescueScreen.MaxPrograms);
        screen.Programs[0].Window.Title.ShouldBe("P1");
    }

    [Theory]
    [InlineData(RescueNewsKind.Closing)]
    [InlineData(RescueNewsKind.Reporting)]
    public void One_thing_at_a_time_and_leaving_at_any_moment(RescueNewsKind busy)
    {
        var screen = Over(isStreamWaiting: true);
        screen.Show([_game]);
        screen.Show(new RescueNews(busy, "Charlie"));

        screen.Choose(new RescueChoice(RescueAction.Report)).ShouldBeNull();
        screen.Choose(new RescueChoice(RescueAction.CloseProgram, _game)).ShouldBeNull();
        screen.Choose(new RescueChoice(RescueAction.Leave)).ShouldNotBeNull();
        screen.Choose(new RescueChoice(RescueAction.OpenPlaynite)).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(RescueNewsKind.Closed, true)]
    [InlineData(RescueNewsKind.Reported, true)]
    [InlineData(RescueNewsKind.NotClosed, false)]
    [InlineData(RescueNewsKind.NotAllowed, false)]
    [InlineData(RescueNewsKind.NotReported, false)]
    public void What_is_over_lets_the_person_ask_again(RescueNewsKind kind, bool isGood)
    {
        var screen = Over(isStreamWaiting: true);
        screen.Show(new RescueNews(kind));

        screen.News!.IsGood.ShouldBe(isGood);
        screen.Choose(new RescueChoice(RescueAction.Report)).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(WindowActionStatus.Ended, RescueNewsKind.Closed)]
    [InlineData(WindowActionStatus.Gone, RescueNewsKind.Closed)]
    [InlineData(WindowActionStatus.NotAllowed, RescueNewsKind.NotAllowed)]
    [InlineData(WindowActionStatus.Refused, RescueNewsKind.NotClosed)]
    [InlineData(WindowActionStatus.Blocked, RescueNewsKind.NotClosed)]
    [InlineData(WindowActionStatus.Failed, RescueNewsKind.NotClosed)]
    public void Each_answer_of_closing_has_its_news(WindowActionStatus status, RescueNewsKind kind) =>
        RescueNews.OfClosing(status, "Charlie").ShouldBe(new RescueNews(kind, "Charlie"));

    [Theory]
    [InlineData(RescueTask.TakeOver, RescueHeading.NotBack)]
    [InlineData(RescueTask.Frozen, RescueHeading.BackInPart)]
    [InlineData(RescueTask.Pc, RescueHeading.BackInPart)]
    [InlineData(RescueTask.Rtss, RescueHeading.BackInPart)]
    [InlineData(RescueTask.App, RescueHeading.BackInPart)]
    public void The_title_says_when_something_failed_and_the_person_can_still_choose(RescueTask failed, RescueHeading heading)
    {
        var screen = Over(isStreamWaiting: true);
        screen.Show(new RescueLine(failed, RescueStatus.Failed, "Error"));

        screen.Heading.ShouldBe(heading);
        screen.Choices.Count.ShouldBe(3);
        screen.Lines[(int)failed].Status.ShouldBe(RescueStatus.Failed);
    }

    private static StuckProgram Program(int id, string title, StuckReason reason) =>
        new(new DesktopWindow(id * 10, title, new ProcessIdentity(id, title, DateTimeOffset.UnixEpoch), false, false), reason);

    private static List<RescueAction> ActionsOf(RescueScreen screen) => [.. screen.Choices.Select(choice => choice.Action)];

    private static void Down(RescueScreen screen, int times)
    {
        for (int i = 0; i < times; i++)
        {
            screen.Press(NavInput.Down).ShouldBeNull();
        }
    }

    private static RescueScreen Over(bool isStreamWaiting)
    {
        var screen = new RescueScreen(isStreamWaiting);
        foreach (var line in RescueLine.All)
        {
            screen.Show(line with { Status = RescueStatus.NothingToDo });
        }

        return screen;
    }
}
