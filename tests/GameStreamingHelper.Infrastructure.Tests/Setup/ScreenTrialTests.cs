using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Display;
using GameStreamingHelper.Infrastructure.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Setup;

/// <summary>E5g: the real screen of a machine that is thrown away afterwards changes and comes back (P2), also when the app died halfway.</summary>
public sealed class ScreenTrialTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "shtests", Guid.NewGuid().ToString("N"));

    private string SnapshotFile => Path.Combine(_folder, "screen-trial.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_tela_de_verdade_muda_e_volta()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("GSH_COMPONENT_TRIAL") == "1", "Muda a tela de verdade; só roda na máquina de teste.");
        var token = TestContext.Current.CancellationToken;
        var before = WindowsScreenResolutions.Current().ShouldNotBeNull();
        var trial = new ScreenTrial(
            NewScreen(), (work, stopping) => work(stopping), WindowsScreenResolutions.Current, WindowsScreenResolutions.List, () => false, TimeProvider.System, NullDiagnosticLog.Instance);
        var target = trial.Choose().ShouldNotBeNull("sizes of the screen: " + string.Join(", ", WindowsScreenResolutions.List()));
        Resolution? seen = null;

        var run = trial.RunAsync(_ => seen = WindowsScreenResolutions.Current(), token);
        await trial.StopAsync();

        (await run).ShouldBe(ScreenTrialEnd.Back);
        seen.ShouldBe(target);
        WindowsScreenResolutions.Current().ShouldBe(before);
        File.Exists(SnapshotFile).ShouldBeFalse();

        // The app dies with the screen changed, and the next one finds the file.
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var again = trial.RunAsync(_ => changed.TrySetResult(), token);
        await changed.Task.WaitAsync(TimeSpan.FromSeconds(30), token);
        WindowsScreenResolutions.Current().ShouldBe(target);
        (await NewScreen().RestoreAsync(token)).Status.ShouldBe(RestoreStatus.Restored);
        WindowsScreenResolutions.Current().ShouldBe(before);
        await trial.StopAsync();
        await again;
        WindowsScreenResolutions.Current().ShouldBe(before);
    }

    private SessionOrchestrator NewScreen() => new([new PrimaryDisplayModule()], new FileSessionSnapshotStore(SnapshotFile), new UptimeBootIdentityProvider());
}
