using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Tests.Channel;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Playnite;

/// <summary>"Quit" in Moonlight reaches the app while fullscreen Playnite is still closing (D-MODO-JANELA-NAO-VOLTA-NO-SAIR,
/// addendum 15 of docs/adr/0062-porteiro-da-transmissao-playnite-ja-aberto.md).</summary>
public sealed class PlayniteDesktopReturnTests : IDisposable
{
    private readonly FakePlayniteDesktop _desktop = new() { Mark = new PlayniteDesktopMark("x", FromThisBoot: true), FullscreenOpen = true };
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch);
    private readonly List<string> _log = [];
    private readonly CancellationTokenSource _app = new();
    private readonly PlayniteDesktopReturn _return;
    private readonly TriggerChannelHandler _handler;
    private TaskCompletionSource? _wait;

    public PlayniteDesktopReturnTests()
    {
        var log = new ListLog(_log);
        var module = new PlayniteDesktopModule(_desktop, log);
        _return = new PlayniteDesktopReturn(module, _time, DelayAsync, log);
        var profile = TestProfiles.FollowClient();
        var settings = new AppSettings
        {
            SchemaVersion = SettingsSchema.CurrentVersion,
            DefaultProfileId = profile.Id,
            Profiles = [profile],
        };
        var orchestrator = new SessionOrchestrator([module], new FakeSessionSnapshotStore(), new FakeBootIdentityProvider(), _time);
        _handler = new TriggerChannelHandler(orchestrator, new FakeCurrentSettingsProvider(settings), playniteDesktop: _return);
    }

    [Fact]
    public async Task ReopensAsSoonAsFullscreenPlayniteCloses()
    {
        await QuitWhilePlayniteIsClosingAsync();
        Pass(seconds: 4);
        _desktop.Started.ShouldBeEmpty();

        _desktop.FullscreenOpen = false;
        Pass(seconds: 2);

        _desktop.Started.ShouldBe(["x"]);
        _desktop.Mark.ShouldBeNull();
        await WaitEndedAsync();
        _wait.ShouldBeNull();
    }

    [Fact]
    public async Task AnotherStreamStopsTheWaitAndItsEndReopens()
    {
        await QuitWhilePlayniteIsClosingAsync();

        await SendAsync(TriggerOp.SessionStart);
        await WaitEndedAsync();
        _desktop.FullscreenOpen = false;
        Pass(seconds: 90);

        _desktop.Started.ShouldBeEmpty();
        _desktop.Mark.ShouldNotBeNull();

        await SendAsync(TriggerOp.SessionEnd);
        _desktop.Started.ShouldBe(["x"]);
    }

    [Fact]
    public async Task GivesUpAfterAMinuteAndKeepsTheMark()
    {
        await QuitWhilePlayniteIsClosingAsync();

        Pass(seconds: 60);
        await WaitEndedAsync();
        _desktop.FullscreenOpen = false;
        Pass(seconds: 60);

        _desktop.Started.ShouldBeEmpty();
        _desktop.Mark.ShouldNotBeNull();
        _log.Count(line => line.StartsWith("Warning", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task ThePersonWhoOpenedDesktopPlayniteMeanwhileGetsNoOther()
    {
        await QuitWhilePlayniteIsClosingAsync();

        _desktop.DesktopOpen = true;
        _desktop.FullscreenOpen = false;
        Pass(seconds: 2);

        await WaitEndedAsync();
        _desktop.Started.ShouldBeEmpty();
        _desktop.Mark.ShouldBeNull();
    }

    [Fact]
    public async Task ADisconnectDoesNotWait()
    {
        // The stream may still be resumed, with fullscreen Playnite where it was.
        await SendAsync(TriggerOp.SessionStart);

        await SendAsync(TriggerOp.SessionEnd, SessionEndReason.Disconnect);

        _wait.ShouldBeNull();
        _return.Running.IsCompleted.ShouldBeTrue();
    }

    [Fact]
    public async Task WithoutAMarkThereIsNothingToWaitFor()
    {
        _desktop.Mark = null;
        await SendAsync(TriggerOp.SessionStart);

        await SendAsync(TriggerOp.SessionEnd);

        _wait.ShouldBeNull();
        _log.ShouldBeEmpty();
    }

    [Fact]
    public async Task ASecondQuitWaitsAgainAndOpensPlayniteOnce()
    {
        await QuitWhilePlayniteIsClosingAsync();
        Pass(seconds: 50);
        await SendAsync(TriggerOp.SessionEnd);
        Pass(seconds: 50);

        _desktop.FullscreenOpen = false;
        Pass(seconds: 10);

        _desktop.Started.ShouldBe(["x"]);
    }

    [Fact]
    public async Task AStreamThatBeginsAheadOfTheLastLookWins()
    {
        // The look found Playnite closed and waits its turn behind a stream that begins.
        using var turn = new SemaphoreSlim(1, 1);
        await turn.WaitAsync(TestContext.Current.CancellationToken);
        _return.StreamEnded(
            async (work, cancellationToken) =>
            {
                await turn.WaitAsync(cancellationToken).ConfigureAwait(false);
                await work(cancellationToken).ConfigureAwait(false);
                turn.Release();
            },
            _app.Token);
        _desktop.FullscreenOpen = false;
        Pass(seconds: 2);
        _return.Running.IsCompleted.ShouldBeFalse();

        _return.StreamStarted();
        turn.Release();
        await WaitEndedAsync();

        _desktop.Started.ShouldBeEmpty();
        _desktop.Mark.ShouldNotBeNull();
    }

    [Fact]
    public async Task TheAppClosingEndsTheWaitQuietly()
    {
        await QuitWhilePlayniteIsClosingAsync();

        await _app.CancelAsync();
        await WaitEndedAsync();

        _desktop.Started.ShouldBeEmpty();
        _desktop.Mark.ShouldNotBeNull();
        _log.ShouldNotContain(line => line.StartsWith("Error", StringComparison.Ordinal));
    }

    public void Dispose()
    {
        _handler.Dispose();
        _app.Dispose();
    }

    /// <summary>What the logs showed: Moonlight leaves (a disconnect), then "Quit" arrives and Playnite still runs.</summary>
    private async Task QuitWhilePlayniteIsClosingAsync()
    {
        await SendAsync(TriggerOp.SessionStart);
        await SendAsync(TriggerOp.SessionEnd, SessionEndReason.Disconnect);
        ChannelResponse quit = await SendAsync(TriggerOp.SessionEnd);

        quit.Ok.ShouldBeTrue();
        _desktop.Started.ShouldBeEmpty();
        _wait.ShouldNotBeNull();
    }

    /// <summary>A wait that never ends fails the test instead of holding it.</summary>
    private Task WaitEndedAsync() => _return.Running.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

    private Task<ChannelResponse> SendAsync(string op, string? reason = null) =>
        _handler.HandleAsync(new TriggerRequest { Op = op, Reason = reason, Client = new ClientInfo { Name = "Tablet" } }, _app.Token);

    private Task DelayAsync(TimeSpan time, CancellationToken cancellationToken)
    {
        time.ShouldBe(PlayniteDesktopReturn.Reading);
        var wait = new TaskCompletionSource();
        _wait = wait;
        cancellationToken.Register(() => wait.TrySetCanceled(cancellationToken));
        return wait.Task;
    }

    /// <summary>Time goes by, one look at a time; whatever follows a wait runs here, before the next one.</summary>
    private void Pass(int seconds)
    {
        // With a context of its own, the test runner would send what comes after each wait to another thread.
        SynchronizationContext? before = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            for (int passed = 0; passed < seconds; passed += (int)PlayniteDesktopReturn.Reading.TotalSeconds)
            {
                _time.Now += PlayniteDesktopReturn.Reading;
                Interlocked.Exchange(ref _wait, null)?.TrySetResult();
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(before);
        }
    }

    private sealed class ListLog(List<string> lines) : IDiagnosticLog
    {
        public void Write(DiagnosticLevel level, string area, string message) => lines.Add($"{level} {message}");
    }
}
