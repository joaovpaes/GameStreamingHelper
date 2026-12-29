using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Infrastructure.Health;
using GameStreamingHelper.Infrastructure.Sunshine;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Health;

/// <summary>E5b: what the Health screen reads, over a pretend Program Files.</summary>
public sealed class WindowsHealthProbeTests : IDisposable
{
    private readonly string _programFiles = Directory.CreateTempSubdirectory("gsh-health-").FullName;

    public void Dispose() => Directory.Delete(_programFiles, recursive: true);

    // The file and the address are the ones the makers name when they say the old one is gone (docs.nefarius.at, ViGEm end of life).
    [Theory]
    [InlineData("[General]\nURL=https://updates.vigem.org/api/github/ViGEm/ViGEmBus/updates", true)]
    [InlineData("[General]\nURL=https://aiu.api.nefarius.systems/api/github/ViGEm/ViGEmBus/updates", false)]
    public void Acha_o_atualizador_do_ViGEmBus_com_o_endereco_antigo(string content, bool expected)
    {
        Probe().HasOldViGEmBusUpdater().ShouldBeFalse("a PC without it");
        string folder = Directory.CreateDirectory(Path.Combine(_programFiles, "Nefarius Software Solutions", "ViGEm Bus Driver")).FullName;
        File.WriteAllText(Path.Combine(folder, "ViGEmBus.inf"), "vigem.org");
        Probe().HasOldViGEmBusUpdater().ShouldBeFalse("the driver by itself");

        File.WriteAllText(Path.Combine(folder, "ViGEmBus_Updater.ini"), content);

        Probe().HasOldViGEmBusUpdater().ShouldBe(expected);
    }

    [Fact]
    public void Acha_o_registro_onde_o_Sunshine_grava()
    {
        Probe().FindSunshineLog().ShouldBeNull();
        string config = Directory.CreateDirectory(Path.Combine(_programFiles, "Sunshine", "config")).FullName;
        Probe().FindSunshineLog().ShouldBe(Path.Combine(config, "sunshine.log"));
        Probe().FileExists(Path.Combine(config, "sunshine.log")).ShouldBeFalse();

        File.WriteAllText(Path.Combine(config, "sunshine.conf"), "log_path = other.log\n");
        File.WriteAllText(Path.Combine(config, "other.log"), "a\nb\n");

        string log = Probe().FindSunshineLog()!;
        log.ShouldBe(Path.Combine(config, "other.log"));
        Probe().FileExists(log).ShouldBeTrue();
        Probe().SampleLog(log).ShouldBe(["a", "b"]);
    }

    // Whatever this PC has: reading it never fails.
    [Fact]
    public async Task Le_o_PC_sem_falhar()
    {
        Probe().WindowsBuild().ShouldBeGreaterThan(10_000);
        var rtss = Probe().Rtss();
        (rtss.IsRunning && rtss.CanStart).ShouldBeFalse();
        Probe().Extension(_programFiles).ShouldBe(PlayniteExtensionState.FolderInvalid);
        await Probe().AdministratorAsync(TestContext.Current.CancellationToken);
    }

    private WindowsHealthProbe Probe() =>
        new(new WindowsSunshineConfiguration("missing.exe", () => Path.Combine(_programFiles, @"Sunshine\tools\sunshinesvc.exe"), _programFiles, () => false), _programFiles);
}
