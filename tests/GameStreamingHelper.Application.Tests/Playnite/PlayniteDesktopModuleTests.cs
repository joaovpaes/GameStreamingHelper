using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Launcher;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Tests.Channel;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Playnite;

public sealed class PlayniteDesktopModuleTests
{
    private readonly FakePlayniteDesktop _desktop = new();

    [Fact]
    public async Task IsAlwaysRevertedAtTheEnd()
    {
        ApplyOutcome outcome = await Module().ApplyAsync(new DesiredEnvironment(), TestContext.Current.CancellationToken);

        outcome.Status.ShouldBe(ApplyStatus.Changed);
        _desktop.Started.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReopensTheDesktopPlayniteTheGateClosedAndForgetsTheMark()
    {
        _desktop.Mark = new PlayniteDesktopMark(@"C:\p\Playnite.DesktopApp.exe", FromThisBoot: true);

        RevertOutcome outcome = await RevertAsync();

        outcome.Reverted.ShouldBeTrue();
        outcome.ErrorMessage.ShouldBeNull();
        _desktop.Started.ShouldBe([@"C:\p\Playnite.DesktopApp.exe"]);
        _desktop.Mark.ShouldBeNull();
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public async Task ForgetsAMarkThatIsOldOrNoLongerNeeded(bool desktopOpen, bool thisBoot, bool fullscreenOpen)
    {
        _desktop.Mark = new PlayniteDesktopMark("x", thisBoot);
        _desktop.DesktopOpen = desktopOpen;
        _desktop.FullscreenOpen = fullscreenOpen;

        await RevertAsync();

        _desktop.Started.ShouldBeEmpty();
        _desktop.Mark.ShouldBeNull();
    }

    [Fact]
    public async Task KeepsTheMarkWhileFullscreenPlayniteStillRuns()
    {
        // Opening the desktop one now would switch Playnite's mode and end the stream.
        _desktop.Mark = new PlayniteDesktopMark("x", FromThisBoot: true);
        _desktop.FullscreenOpen = true;

        await RevertAsync();

        _desktop.Started.ShouldBeEmpty();
        _desktop.Mark.ShouldNotBeNull();
    }

    [Fact]
    public async Task WarnsAndForgetsTheMarkWhenPlayniteCannotBeStarted()
    {
        // Never a failed revert: that would keep the snapshot and block the next session.
        _desktop.Mark = new PlayniteDesktopMark("x", FromThisBoot: true);
        _desktop.StartFailure = "FileNotFoundException";

        RevertOutcome outcome = await RevertAsync();

        outcome.Reverted.ShouldBeTrue();
        outcome.ErrorMessage.ShouldNotBeNull();
        _desktop.Mark.ShouldBeNull();
    }

    [Fact]
    public async Task RemovesTheSafeStartMarkerBeforeOpeningPlaynite()
    {
        // A Playnite ended while it opens leaves it, and the next one asks about safe mode, waiting for a click.
        _desktop.Mark = new PlayniteDesktopMark("x", FromThisBoot: true);

        await RevertAsync();

        _desktop.Calls.ShouldBe(["clear x", "start x"]);
    }

    [Fact]
    public async Task OpensPlayniteEvenWhenTheSafeStartMarkerStays()
    {
        _desktop.Mark = new PlayniteDesktopMark("x", FromThisBoot: true);
        _desktop.SafeStart = new SafeStartClearResult(0, "IOException");

        RevertOutcome outcome = await RevertAsync();

        outcome.Reverted.ShouldBeTrue();
        _desktop.Started.ShouldBe(["x"]);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task LeavesTheSafeStartMarkerOfAPlayniteThatRuns(bool desktopOpen, bool fullscreenOpen)
    {
        _desktop.Mark = new PlayniteDesktopMark("x", FromThisBoot: true);
        _desktop.DesktopOpen = desktopOpen;
        _desktop.FullscreenOpen = fullscreenOpen;

        await RevertAsync();

        _desktop.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task DoesNothingWithoutAMark()
    {
        RevertOutcome outcome = await RevertAsync();

        outcome.Reverted.ShouldBeTrue();
        _desktop.Started.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReopensOnQuitAfterTheDisconnectAlreadyRevertedTheSession()
    {
        // AP4, 2026-12-14: Moonlight leaves the stream before "Quit", so the disconnect reverts the session
        // with fullscreen Playnite still open, and the quit finds nothing left to revert.
        _desktop.Mark = new PlayniteDesktopMark("x", FromThisBoot: true);
        _desktop.FullscreenOpen = true;
        using var handler = NewHandler();
        await SendAsync(handler, TriggerOp.SessionStart);
        await SendAsync(handler, TriggerOp.SessionEnd, SessionEndReason.Disconnect);
        _desktop.Started.ShouldBeEmpty();

        _desktop.FullscreenOpen = false;
        ChannelResponse quit = await SendAsync(handler, TriggerOp.SessionEnd);

        quit.State.ShouldBe(ChannelState.NothingToDo);
        _desktop.Started.ShouldBe(["x"]);
        _desktop.Mark.ShouldBeNull();
    }

    [Fact]
    public async Task ADisconnectWithNothingToRevertDoesNotReopen()
    {
        // The client may still resume: only the real end of the stream reopens.
        _desktop.Mark = new PlayniteDesktopMark("x", FromThisBoot: true);
        using var handler = NewHandler();

        await SendAsync(handler, TriggerOp.SessionEnd, SessionEndReason.Disconnect);

        _desktop.Started.ShouldBeEmpty();
        _desktop.Mark.ShouldNotBeNull();
    }

    private TriggerChannelHandler NewHandler()
    {
        var profile = TestProfiles.FollowClient();
        var settings = new AppSettings
        {
            SchemaVersion = SettingsSchema.CurrentVersion,
            DefaultProfileId = profile.Id,
            Profiles = [profile],
        };
        PlayniteDesktopModule module = Module();
        var orchestrator = new SessionOrchestrator(
            [module], new FakeSessionSnapshotStore(), new FakeBootIdentityProvider(), new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        var desktopReturn = new PlayniteDesktopReturn(module, TimeProvider.System, Task.Delay, new RecordingLog());
        return new TriggerChannelHandler(orchestrator, new FakeCurrentSettingsProvider(settings), playniteDesktop: desktopReturn);
    }

    private static Task<ChannelResponse> SendAsync(TriggerChannelHandler handler, string op, string? reason = null) =>
        handler.HandleAsync(
            new TriggerRequest { Op = op, Reason = reason, Client = new ClientInfo { Name = "Tablet" } },
            TestContext.Current.CancellationToken);

    private PlayniteDesktopModule Module() => new(_desktop, new RecordingLog());

    private async Task<RevertOutcome> RevertAsync()
    {
        PlayniteDesktopModule module = Module();
        ModuleSnapshot snapshot = await module.CaptureAsync(TestContext.Current.CancellationToken);
        return await module.RevertAsync(snapshot, TestContext.Current.CancellationToken);
    }

    private sealed class RecordingLog : IDiagnosticLog
    {
        public void Write(DiagnosticLevel level, string area, string message)
        {
        }
    }
}
