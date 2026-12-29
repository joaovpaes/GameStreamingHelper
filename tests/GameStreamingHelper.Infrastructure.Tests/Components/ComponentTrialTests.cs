using System.Diagnostics;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Infrastructure.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Components;

/// <summary>
/// The real thing, on a machine that is thrown away afterwards: downloads the approved files and installs them. Only the weekly workflow, and a
/// pull request that changes the approved list, turn it on.
/// </summary>
public sealed class ComponentTrialTests
{
    private const string EnableVariable = "GSH_COMPONENT_TRIAL";

    /// <summary>The published auxiliary, the one people get.</summary>
    private const string AuxiliaryVariable = "GSH_COMPONENT_AUXILIARY";

    [Fact]
    public async Task Playnite_aprovado_baixa_e_instala_numa_maquina_limpa()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(EnableVariable) == "1", "Instala programas de verdade; só roda onde " + EnableVariable + "=1.");
        var installed = new WindowsInstalledComponents(() => null);
        Assert.SkipUnless(IsMissing(installed, ComponentId.Playnite), "O Playnite já está neste PC.");
        using var downloads = new ComponentDownloads();
        var playnite = new PlayniteInstaller(() => false);
        var service = new ComponentService(installed, downloads, playnite, playnite, () => false, TimeProvider.System, new OutputLog());
        service.Look();

        await service.InstallAsync([ComponentId.Playnite], TestContext.Current.CancellationToken);

        service.All[0].ShouldBe(new ComponentState(ComponentId.Playnite, ComponentStanding.Ready, ApprovedComponents.Playnite.Version) { JustArrived = true });
        downloads.IsHere(ApprovedComponents.Playnite).ShouldBeFalse("the installed one leaves no installer behind");
    }

    /// <summary>UAC is off on the runner: the request for an administrator goes through by itself.</summary>
    [Fact]
    public async Task Os_que_pedem_administrador_instalam_num_pedido_so()
    {
        string? auxiliary = Environment.GetEnvironmentVariable(AuxiliaryVariable);
        Assert.SkipUnless(Environment.GetEnvironmentVariable(EnableVariable) == "1" && auxiliary is not null, "Instala programas de verdade; só roda onde " + EnableVariable + "=1.");
        var installed = new WindowsInstalledComponents(() => null);
        ComponentId[] wanted = [ComponentId.Sunshine, ComponentId.ViGEmBus, ComponentId.Rtss];
        Assert.SkipUnless(Array.TrueForAll(wanted, id => IsMissing(installed, id)), "Um deles já está neste PC.");
        using var downloads = new ComponentDownloads();
        var administrator = new AdministratorInstaller(auxiliary);
        var service = new ComponentService(installed, downloads, administrator, administrator, () => false, TimeProvider.System, new OutputLog());
        service.Look();

        await service.InstallAsync(wanted, TestContext.Current.CancellationToken);

        service.All.Where(state => wanted.Contains(state.Id)).ShouldBe(
            wanted.Select(id => new ComponentState(id, ComponentStanding.Ready, ApprovedComponents.Of(id).Version) { JustArrived = true }));
        IsRunning("SunshineService").ShouldBeTrue();
        IsRunning("ViGEmBus").ShouldBeTrue();
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Directory.Exists(Path.Combine(programFiles, ElevatedCloseContract.InstallFolderName)).ShouldBeFalse("the auxiliary cleans up after itself");

        // The files are gone by now, so there is nothing approved to install.
        (await administrator.InstallAsync([ApprovedComponents.Sunshine], TestContext.Current.CancellationToken))
            .Single().Outcome.ShouldBe(ComponentInstallOutcome.WrongFile);

        // With RTSS open its installer asks to restart the PC, also in silence: the auxiliary has to see it before.
        string rtss = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "RivaTuner Statistics Server", "RTSS.exe");
        using var open = Process.Start(new ProcessStartInfo(rtss) { UseShellExecute = true })!;
        await Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        administrator.IsOpen(ComponentId.Rtss).ShouldBeTrue();
        (await administrator.InstallAsync([ApprovedComponents.Rtss], TestContext.Current.CancellationToken))
            .Single().Outcome.ShouldBe(ComponentInstallOutcome.InUse);
    }

    [Theory]
    [InlineData(ComponentId.Playnite)]
    [InlineData(ComponentId.Sunshine)]
    [InlineData(ComponentId.ViGEmBus)]
    [InlineData(ComponentId.Rtss)]
    public async Task Cada_endereco_entrega_o_arquivo_aprovado(ComponentId id)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(EnableVariable) == "1", "Baixa até 160 MB; só roda onde " + EnableVariable + "=1.");
        string folder = Directory.CreateTempSubdirectory("gsh-trial-").FullName;
        try
        {
            using var downloads = new ComponentDownloads(folder);

            (await downloads.DownloadAsync(ApprovedComponents.Of(id), _ => { }, TestContext.Current.CancellationToken)).ShouldBe(ComponentDownloadEnd.Here);

            Directory.GetFiles(folder).Select(Path.GetFileName).ShouldBe([ApprovedComponents.Of(id).Setup.Name]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static bool IsMissing(WindowsInstalledComponents installed, ComponentId id) =>
        ComponentRule.StandingOf(installed.Find(id), ApprovedComponents.Of(id).Version) == ComponentStanding.Missing;

    private static bool IsRunning(string service)
    {
        using var query = Process.Start(new ProcessStartInfo("sc.exe", "query " + service) { RedirectStandardOutput = true, UseShellExecute = false })!;
        return query.StandardOutput.ReadToEnd().Contains("RUNNING", StringComparison.Ordinal);
    }

    private sealed class OutputLog : IDiagnosticLog
    {
        public void Write(DiagnosticLevel level, string area, string message) => TestContext.Current.TestOutputHelper?.WriteLine(message);

        public void Write(DiagnosticLevel level, string area, DiagnosticEvent logEvent, string message) => Write(level, area, message);
    }
}
