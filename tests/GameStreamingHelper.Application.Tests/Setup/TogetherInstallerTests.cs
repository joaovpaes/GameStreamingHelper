using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Setup;

/// <summary>E5e: the change in Sunshine goes along with the installation, or not at all.</summary>
public sealed class TogetherInstallerTests
{
    private static readonly SunshineFiles _files = new("a = 1\n", null);

    private readonly FakeInstaller _alone = new([]);
    private readonly FakeBoth _both = new();
    private readonly TogetherInstaller _installer;

    public TogetherInstallerTests() => _installer = new TogetherInstaller(_alone, _both);

    [Fact]
    public async Task Sem_nada_para_levar_junto_e_so_o_instalador()
    {
        _alone.Open.Add(ComponentId.Rtss);

        (await InstallAsync(ComponentId.Rtss)).Single().Outcome.ShouldBe(ComponentInstallOutcome.Done);

        _alone.Runs.Count.ShouldBe(1);
        _both.Asked.ShouldBeEmpty();
        _installer.TakeAnswer().ShouldBe((false, null));
        _installer.IsOpen(ComponentId.Rtss).ShouldBeTrue();
        _installer.IsOpen(ComponentId.Sunshine).ShouldBeFalse();
    }

    [Fact]
    public async Task A_mudanca_vai_junto_uma_vez_so()
    {
        _installer.TakeAlong(_files, () => SunshineParts.Screen, controllerWaits: false);

        (await InstallAsync(ComponentId.ViGEmBus)).Single().Outcome.ShouldBe(ComponentInstallOutcome.RestartNeeded);
        await InstallAsync(ComponentId.Rtss);

        _both.Asked.ShouldBe([(ComponentId.ViGEmBus, _files, SunshineParts.Screen)]);
        _alone.Runs.Single().ShouldBe([ComponentId.Rtss]);
        _installer.TakeAnswer().ShouldBe((true, _both.Answer));
        _installer.TakeAnswer().ShouldBe((false, null));
    }

    /// <summary>The download of Sunshine failed, and the others went on without it.</summary>
    [Fact]
    public async Task O_Sunshine_novo_que_nao_vai_ser_instalado_nao_e_configurado()
    {
        _installer.TakeAlong(null, () => SunshineParts.Screen, controllerWaits: false);

        await InstallAsync(ComponentId.Rtss);

        _both.Asked.ShouldBeEmpty();
        _installer.TakeAnswer().ShouldBe((true, null), "there was a prompt, and there will not be another");
    }

    [Theory]
    [InlineData(ComponentId.ViGEmBus, true, SunshineParts.Controller | SunshineParts.Log)]
    [InlineData(ComponentId.Rtss, true, SunshineParts.Log)]
    [InlineData(ComponentId.Rtss, false, SunshineParts.Controller | SunshineParts.Log)]
    public async Task O_controle_so_vai_junto_com_o_ViGEmBus_que_ele_espera(ComponentId installed, bool waits, SunshineParts expected)
    {
        _installer.TakeAlong(_files, () => SunshineParts.Controller | SunshineParts.Log, waits);

        await InstallAsync(installed);

        _both.Asked.ShouldBe([(installed, _files, expected)]);
    }

    [Fact]
    public async Task O_Sunshine_novo_e_configurado_no_mesmo_pedido()
    {
        _installer.TakeAlong(null, () => SunshineParts.All, controllerWaits: false);

        await InstallAsync(ComponentId.Sunshine);

        _both.Asked.ShouldBe([(ComponentId.Sunshine, null, SunshineParts.All)]);
    }

    [Fact]
    public async Task Nenhum_ajuste_escolhido_e_so_o_instalador()
    {
        _installer.TakeAlong(_files, () => SunshineParts.None, controllerWaits: false);

        await InstallAsync(ComponentId.Sunshine);

        _alone.Runs.Count.ShouldBe(1);
    }

    /// <summary>E22: Playnite installs before, and only then is it known whether Sunshine can open it.</summary>
    [Fact]
    public async Task O_que_vai_junto_so_e_decidido_na_hora_de_instalar()
    {
        var parts = SunshineParts.None;
        _installer.TakeAlong(_files, () => parts, controllerWaits: false);
        parts = SunshineParts.App;

        await InstallAsync(ComponentId.Sunshine);

        _both.Asked.ShouldBe([(ComponentId.Sunshine, _files, SunshineParts.App)]);
    }

    /// <summary>Nothing got as far as an installer: what was asked for does not wait for another day.</summary>
    [Fact]
    public async Task Ver_a_resposta_desiste_do_que_nao_foi()
    {
        _installer.TakeAlong(_files, () => SunshineParts.Screen, controllerWaits: false);
        _installer.TakeAnswer().ShouldBe((false, null));

        await InstallAsync(ComponentId.Sunshine);

        _both.Asked.ShouldBeEmpty();
    }

    private Task<IReadOnlyList<ComponentInstallResult>> InstallAsync(ComponentId id) =>
        _installer.InstallAsync([ApprovedComponents.Of(id)], TestContext.Current.CancellationToken);

    private sealed class FakeBoth : IPcSetup
    {
        public List<(ComponentId Id, SunshineFiles? Seen, SunshineParts Parts)> Asked { get; } = [];

        public SunshineSetupResult Answer { get; } = new(SunshineSetupOutcome.StreamOn, 1);

        public Task<PcSetupResult> RunAsync(IReadOnlyList<ApprovedComponent> components, SunshineFiles? seen, SunshineParts parts, CancellationToken cancellationToken)
        {
            Asked.Add((components.Single().Id, seen, parts));
            return Task.FromResult(new PcSetupResult([new ComponentInstallResult(ComponentInstallOutcome.RestartNeeded, 1)], Answer));
        }
    }
}
