using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Infrastructure.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Components;

/// <summary>Only what asks for no administrator: the CI runner has UAC off, so a real request there would really install. That is the work of
/// <see cref="ComponentTrialTests"/>.</summary>
public sealed class AdministratorInstallerTests
{
    [Fact]
    public async Task Sem_o_auxiliar_ao_lado_do_app_falha_sem_pedir_nada()
    {
        var installer = new AdministratorInstaller(Path.Combine(Path.GetTempPath(), "no-such-" + Guid.NewGuid().ToString("N"), ElevatedCloseContract.ExecutableName));

        var results = await installer.InstallAsync([ApprovedComponents.Sunshine, ApprovedComponents.Rtss], TestContext.Current.CancellationToken);

        results.Count.ShouldBe(2);
        results.ShouldAllBe(result => result.Outcome == ComponentInstallOutcome.Failed);
    }

    [Fact]
    public async Task Sem_o_auxiliar_o_pedido_dos_dois_falha_sem_pedir_nada()
    {
        var installer = new AdministratorInstaller(Path.Combine(Path.GetTempPath(), "no-such-" + Guid.NewGuid().ToString("N"), ElevatedCloseContract.ExecutableName));

        var result = await installer.RunAsync([ApprovedComponents.Sunshine], seen: null, SunshineParts.Screen, TestContext.Current.CancellationToken);

        result.Programs.Single().Outcome.ShouldBe(ComponentInstallOutcome.Failed);
        result.Sunshine!.Outcome.ShouldBe(SunshineSetupOutcome.Failed);
    }

    [Fact]
    public void So_o_RTSS_precisa_estar_fechado() => new AdministratorInstaller().IsOpen(ComponentId.Sunshine).ShouldBeFalse();
}
