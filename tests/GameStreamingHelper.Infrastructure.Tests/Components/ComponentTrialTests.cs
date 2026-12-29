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

    [Fact]
    public async Task Playnite_aprovado_baixa_e_instala_numa_maquina_limpa()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable(EnableVariable) == "1", "Instala programas de verdade; só roda onde " + EnableVariable + "=1.");
        var installed = new WindowsInstalledComponents(() => null);
        Assert.SkipUnless(ComponentRule.StandingOf(installed.Find(ComponentId.Playnite), ApprovedComponents.Playnite.Version) == ComponentStanding.Missing, "O Playnite já está neste PC.");
        using var downloads = new ComponentDownloads();
        var playnite = new PlayniteInstaller(() => false);
        var service = new ComponentService(installed, downloads, playnite, playnite, () => false, TimeProvider.System, new OutputLog());
        service.Look();

        await service.InstallAsync([ComponentId.Playnite], TestContext.Current.CancellationToken);

        service.All[0].ShouldBe(new ComponentState(ComponentId.Playnite, ComponentStanding.Ready, ApprovedComponents.Playnite.Version));
        downloads.IsHere(ApprovedComponents.Playnite).ShouldBeFalse("the installed one leaves no installer behind");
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

            (await downloads.DownloadAsync(ApprovedComponents.Of(id), _ => { }, TestContext.Current.CancellationToken)).ShouldBeTrue();

            Directory.GetFiles(folder).Select(Path.GetFileName).ShouldBe([ApprovedComponents.Of(id).Setup.Name]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class OutputLog : IDiagnosticLog
    {
        public void Write(DiagnosticLevel level, string area, string message) => TestContext.Current.TestOutputHelper?.WriteLine(message);

        public void Write(DiagnosticLevel level, string area, DiagnosticEvent logEvent, string message) => Write(level, area, message);
    }
}
