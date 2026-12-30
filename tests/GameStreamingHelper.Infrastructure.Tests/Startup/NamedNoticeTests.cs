using GameStreamingHelper.Infrastructure.Startup;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Startup;

/// <summary>Over the real event of Windows. What the gate says with it is in <c>LaunchWaitReleaseTests</c>.</summary>
public sealed class NamedNoticeTests
{
    private readonly string _name = @"Local\GameStreamingHelper.Tests." + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Who_listens_hears_it()
    {
        using var heard = new SemaphoreSlim(0);
        using var listener = NamedNotice.Listen(_name, () => heard.Release()).ShouldNotBeNull();

        NamedNotice.Signal(_name).ShouldBeTrue();

        (await heard.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).ShouldBeTrue();
    }

    [Fact]
    public void With_nobody_listening_who_speaks_knows_it() => NamedNotice.Signal(_name).ShouldBeFalse();

    // Another program of the person may have the name for something else.
    [Fact]
    public void A_name_that_is_not_a_notice_is_nobody_listening()
    {
        using var other = new Mutex(false, _name);

        NamedNotice.Signal(_name).ShouldBeFalse();
        NamedNotice.Listen(_name, () => { }).ShouldBeNull();
    }
}
