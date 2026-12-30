using System.Diagnostics;
using System.IO.Pipes;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Infrastructure.Rescue;
using GameStreamingHelper.Infrastructure.Startup;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Rescue;

/// <summary>The real lock, process and pipe of Windows, all with names of the test.</summary>
[Collection("Stand-in RTSS")]
public sealed class WindowsRescueWorkTests : IDisposable
{
    private const string FakeRtss = "GAMESTREAMINGHELPER_FAKE_RTSS_DIR";

    private readonly StandInApp _app = new();
    private readonly string[] _lock;
    private readonly WindowsRescueWork _work;

    public WindowsRescueWorkTests()
    {
        _lock = [@"Local\" + _app.Name];
        _work = NewWork(_app.HowToStart);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _work.Dispose();
        _app.Dispose();
    }

    [Fact]
    public async Task Until_the_app_opens_again_no_other_copy_can()
    {
        _app.Start();

        (await _work.TakeOverAsync(Token)).ShouldBe(AppTakeoverResult.Ended);
        InstanceLock.TryTake(_lock, out _).ShouldBeNull();

        using var pipe = new NamedPipeServerStream(_app.Name);
        (await _work.OpenAppAsync(Token)).ShouldBeTrue();
        using var free = InstanceLock.TryTake(_lock, out _);
        free.ShouldNotBeNull();
        _app.AreOpen(1).ShouldBeTrue();
    }

    // Someone who holds the name and is not one of the copies: nothing on the PC may change.
    [Fact]
    public async Task With_the_place_taken_the_app_counts_as_still_open()
    {
        using var other = InstanceLock.TryTake(_lock, out _);

        (await _work.TakeOverAsync(Token)).ShouldBe(AppTakeoverResult.StillOpen);
    }

    [Fact]
    public async Task An_app_that_was_kept_closed_opens_when_the_rescue_closes()
    {
        await _work.TakeOverAsync(Token);

        _work.OpenAppIfLeftClosed();
        _work.OpenAppIfLeftClosed();

        _app.AreOpen(1).ShouldBeTrue();
    }

    [Fact]
    public async Task An_app_that_is_not_there_does_not_open()
    {
        using var work = NewWork(new ProcessStartInfo(_app.Path + ".gone.exe") { UseShellExecute = false });

        (await work.OpenAppAsync(Token)).ShouldBeFalse();
    }

    [Fact]
    public void The_app_opens_in_the_tray_and_away_from_its_folder()
    {
        var start = WindowsRescueWork.InTheTray(_app.Path);

        start.FileName.ShouldBe(_app.Path);
        start.Arguments.ShouldBe("--minimized");
        start.WorkingDirectory.ShouldNotBe(Path.GetDirectoryName(_app.Path));
    }

    [Fact]
    public void The_menu_of_Playnite_opens_the_rescue_that_keeps_it_open()
    {
        var start = WindowsRescueWork.FromPlaynite(_app.Path);

        string[] arguments = start.Arguments.Split(' ');
        RescueRequest.IsRequested(arguments).ShouldBeTrue();
        RescueRequest.IsFromPlaynite(arguments).ShouldBeTrue();
        RescueRequest.GateOf(arguments).ShouldBeNull();
        RescueRequest.HasScreen(arguments).ShouldBeTrue();
        start.WorkingDirectory.ShouldNotBe(Path.GetDirectoryName(_app.Path));
    }

    [Theory]
    [InlineData(true, RescueRtss.Open)]
    [InlineData(false, RescueRtss.NotInstalled)]
    public async Task RTSS_that_is_open_or_not_installed_is_left_as_it_is(bool exists, RescueRtss expected)
    {
        string folder = Path.GetDirectoryName(_app.Path)!;
        string? before = Environment.GetEnvironmentVariable(FakeRtss);
        Environment.SetEnvironmentVariable(FakeRtss, exists ? folder : Path.Combine(folder, "none"));
        try
        {
            (await _work.OpenRtssAsync(Token)).ShouldBe(expected);
        }
        finally
        {
            Environment.SetEnvironmentVariable(FakeRtss, before);
        }
    }

    private WindowsRescueWork NewWork(ProcessStartInfo app) => new(
        new AppTakeover(new WindowsAppCopies([_app.Name], DateTimeOffset.MaxValue), NullDiagnosticLog.Instance),
        _lock,
        (_, _) => Task.CompletedTask,
        app,
        _app.Name);
}
