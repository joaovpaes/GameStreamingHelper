using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Infrastructure.Startup;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Rescue;

/// <summary>With a program that has a name of its own: the app of the person is never found, asked or ended here.</summary>
public sealed class WindowsAppCopiesTests : IDisposable
{
    private readonly StandInApp _app = new();
    private readonly WindowsAppCopies _copies;

    public WindowsAppCopiesTests() => _copies = new WindowsAppCopies([_app.Name], DateTimeOffset.MaxValue);

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task A_copy_that_listens_leaves_when_it_is_asked()
    {
        ProcessIdentity copy = StartOne(out var process);
        using var listening = NamedNotice.Listen(WindowsAppCopies.LeaveNoticeOf(copy.Id), process.Kill);

        _copies.AskToLeave(copy).ShouldBeTrue();

        (await _copies.WaitForExitAsync(copy, TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).ShouldBeTrue();
        _copies.Others().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_copy_that_does_not_listen_can_be_ended()
    {
        ProcessIdentity copy = StartOne(out _);

        _copies.AskToLeave(copy).ShouldBeFalse();
        (await _copies.EndAsync(copy, TestContext.Current.CancellationToken)).ShouldBeTrue();

        _copies.Others().ShouldBeEmpty();
    }

    // Of two rescues opened together, only the last one stays.
    [Fact]
    public void A_copy_opened_after_this_one_is_left_alone()
    {
        StartOne(out _);

        new WindowsAppCopies([_app.Name]).Others().ShouldBeEmpty();
    }

    [Fact]
    public void This_copy_hears_its_own_notice_only()
    {
        using var heard = new ManualResetEventSlim();
        using var listening = WindowsAppCopies.ListenToLeave(heard.Set);

        _copies.AskToLeave(new ProcessIdentity(Environment.ProcessId, "this", DateTimeOffset.MinValue)).ShouldBeTrue();

        heard.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken).ShouldBeTrue();
    }

    private ProcessIdentity StartOne(out System.Diagnostics.Process process)
    {
        process = _app.Start();
        var copy = _copies.Others().ShouldHaveSingleItem();
        copy.Id.ShouldBe(process.Id);
        return copy;
    }
}
