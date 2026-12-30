using GameStreamingHelper.Application.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Session;

public sealed class SessionRestoreResultTests
{
    // The session and the trial of the assistant are two records; the rescue mode has one line for the PC (E13).
    [Theory]
    [InlineData(RestoreStatus.NothingToDo, RestoreStatus.Restored, RestoreStatus.Restored)]
    [InlineData(RestoreStatus.Failed, RestoreStatus.Restored, RestoreStatus.Failed)]
    [InlineData(RestoreStatus.NothingToDo, RestoreStatus.NothingToDo, RestoreStatus.NothingToDo)]
    public void Of_two_records_the_worst_answer_counts(RestoreStatus session, RestoreStatus trial, RestoreStatus expected) =>
        SessionRestoreResult.Together(new() { Status = session }, new() { Status = trial }).Status.ShouldBe(expected);

    [Fact]
    public void What_each_one_says_is_kept()
    {
        var both = SessionRestoreResult.Together(
            new() { Status = RestoreStatus.Incomplete, Problems = ["screen"], RebootDetected = true },
            new() { Status = RestoreStatus.Failed, Problems = ["trial"], Notices = [new UserNotice(UserNotice.SettingsInvalid)], NotRead = true });

        both.Problems.ShouldBe(["screen", "trial"]);
        both.Notices.ShouldHaveSingleItem();
        both.RebootDetected.ShouldBeTrue();
        both.NotRead.ShouldBeTrue();
    }
}
