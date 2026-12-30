using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.Rescue;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Rescue;

/// <summary>What the screen of the rescue mode shows and answers (docs/adr/0027, decision of E13).</summary>
public sealed class RescueScreenTests
{
    [Fact]
    public void It_offers_nothing_while_it_works()
    {
        var screen = new RescueScreen(isStreamWaiting: true);
        screen.Show(new RescueLine(RescueTask.TakeOver, RescueStatus.Done, "Ended"));
        screen.Show(new RescueLine(RescueTask.Frozen, RescueStatus.Working));

        screen.Heading.ShouldBe(RescueHeading.Working);
        screen.Actions.ShouldBeEmpty();
        screen.Selected.ShouldBeNull();
        screen.Press(NavInput.Confirm).ShouldBeNull();
        screen.Press(NavInput.Back).ShouldBeNull();
    }

    [Fact]
    public void In_a_stream_it_goes_on_to_Playnite_or_ends_the_stream()
    {
        var screen = Over(isStreamWaiting: true);

        screen.Heading.ShouldBe(RescueHeading.Back);
        screen.Actions.ShouldBe([RescueAction.OpenPlaynite, RescueAction.Leave]);
        screen.Press(NavInput.Confirm).ShouldBe(RescueAction.OpenPlaynite);
        screen.Press(NavInput.Back).ShouldBe(RescueAction.Leave);
    }

    [Fact]
    public void With_no_stream_it_only_closes() =>
        Over(isStreamWaiting: false).Actions.ShouldBe([RescueAction.Leave]);

    [Fact]
    public void The_choice_moves_and_stops_at_the_ends()
    {
        var screen = Over(isStreamWaiting: true);

        screen.Press(NavInput.Up).ShouldBeNull();
        screen.Selected.ShouldBe(RescueAction.OpenPlaynite);
        screen.Press(NavInput.Down).ShouldBeNull();
        screen.Press(NavInput.Down).ShouldBeNull();
        screen.Selected.ShouldBe(RescueAction.Leave);
        screen.Press(NavInput.X).ShouldBeNull();
        screen.Press(NavInput.Confirm).ShouldBe(RescueAction.Leave);
        screen.Press(NavInput.Up).ShouldBeNull();
        screen.Selected.ShouldBe(RescueAction.OpenPlaynite);
    }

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
        screen.Actions.Count.ShouldBe(2);
        screen.Lines[(int)failed].Status.ShouldBe(RescueStatus.Failed);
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
