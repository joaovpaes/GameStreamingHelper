using GameStreamingHelper.Application.Updates;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Updates;

/// <summary>E4c (ADR 0028, section 3): which notice the person gets about the versions of the app.</summary>
public class AppUpdateNoticeTests
{
    [Theory]
    [InlineData(false, "Update.Found")]
    [InlineData(true, "Update.Ready")]
    public void A_version_that_waits_is_named_with_the_next_step(bool downloaded, string textKey) =>
        AppUpdateNotice.Waiting(new AppUpdate("0.3.1", 1, downloaded)).ShouldBe(new AppUpdateNotice(textKey, "0.3.1", Warning: false));

    [Theory]
    [InlineData(true, "Update.Done", false)]
    [InlineData(false, "Update.NotInstalled", true)]
    public void After_updating_the_notice_names_the_version_that_runs(bool updated, string textKey, bool warning) =>
        AppUpdateNotice.Reopened(updated, "0.3.0").ShouldBe(new AppUpdateNotice(textKey, "0.3.0", warning));
}
