using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Components;

/// <summary>E21c: the app and the auxiliary understand each other (ADR 0017, section 11).</summary>
public sealed class AdministratorRequestTests
{
    private const string Sid = "S-1-5-21-1000-2000-3000-1001";

    [Fact]
    public void O_pedido_so_leva_a_conta_e_nomes()
    {
        string arguments = AdministratorRequest.ArgumentsFor(Sid, [ApprovedComponents.Sunshine, ApprovedComponents.Rtss]);

        arguments.ShouldBe("install-programs S-1-5-21-1000-2000-3000-1001 sunshine rtss");
        var read = ComponentSetupContract.Read(arguments.Split(' ')[1..]);
        read!.Value.Sid.ShouldBe(Sid);
        read.Value.Programs.ShouldBe([ApprovedComponents.Sunshine, ApprovedComponents.Rtss]);
    }

    [Fact]
    public void A_ordem_e_sempre_a_da_lista_aprovada() =>
        ComponentSetupContract.Read([Sid, "rtss", "vigembus", "sunshine"])!.Value.Programs
            .ShouldBe([ApprovedComponents.Sunshine, ApprovedComponents.ViGEmBus, ApprovedComponents.Rtss]);

    [Theory]
    [InlineData()]
    [InlineData(Sid)]
    [InlineData(Sid, "")]
    [InlineData(Sid, "Sunshine")]
    [InlineData(Sid, "sunshine", "sunshine")]
    [InlineData(Sid, "sunshine", "moonlight")]
    [InlineData(Sid, "sunshine", @"C:\Users\Public\evil.exe")]
    // Installed for the person, without administrator: it has no place here.
    [InlineData(Sid, "playnite")]
    public void Qualquer_outra_coisa_e_recusada(params string[] arguments) => ComponentSetupContract.Read(arguments).ShouldBeNull();

    [Fact]
    public void A_resposta_diz_como_foi_cada_um()
    {
        int code = ComponentSetupAnswer.Of(new Dictionary<ComponentId, ComponentSetupOutcome>
        {
            [ComponentId.Sunshine] = ComponentSetupOutcome.Done,
            [ComponentId.ViGEmBus] = ComponentSetupOutcome.RestartNeeded,
            [ComponentId.Rtss] = ComponentSetupOutcome.InUse,
        });

        AdministratorRequest.OutcomeOf(ComponentId.Sunshine, code).ShouldBe(ComponentInstallOutcome.Done);
        AdministratorRequest.OutcomeOf(ComponentId.ViGEmBus, code).ShouldBe(ComponentInstallOutcome.RestartNeeded);
        AdministratorRequest.OutcomeOf(ComponentId.Rtss, code).ShouldBe(ComponentInstallOutcome.InUse);
        ComponentSetupAnswer.For(ComponentId.Playnite, code).ShouldBe(ComponentSetupOutcome.NotAsked);
    }

    [Theory]
    [InlineData(ComponentSetupOutcome.NotAsked, ComponentInstallOutcome.Failed)]
    [InlineData(ComponentSetupOutcome.Done, ComponentInstallOutcome.Done)]
    [InlineData(ComponentSetupOutcome.RestartNeeded, ComponentInstallOutcome.RestartNeeded)]
    [InlineData(ComponentSetupOutcome.WrongFile, ComponentInstallOutcome.WrongFile)]
    [InlineData(ComponentSetupOutcome.InUse, ComponentInstallOutcome.InUse)]
    [InlineData(ComponentSetupOutcome.StreamOn, ComponentInstallOutcome.StreamOn)]
    [InlineData(ComponentSetupOutcome.Busy, ComponentInstallOutcome.Busy)]
    [InlineData(ComponentSetupOutcome.Failed, ComponentInstallOutcome.Failed)]
    public void Toda_resposta_chega_ao_app(ComponentSetupOutcome told, ComponentInstallOutcome expected)
    {
        foreach (var id in Enum.GetValues<ComponentId>())
        {
            AdministratorRequest.OutcomeOf(id, ComponentSetupAnswer.Of(new Dictionary<ComponentId, ComponentSetupOutcome> { [id] = told })).ShouldBe(expected);
        }
    }

    [Fact]
    public void Recusar_o_aviso_do_Windows_nao_e_uma_falha() =>
        AdministratorRequest.OutcomeOf(ComponentId.Sunshine, null).ShouldBe(ComponentInstallOutcome.NotAllowed);

    [Fact]
    public void Nenhum_outro_codigo_de_saida_passa_por_instalado()
    {
        // Every refusal of the auxiliary, success of its other modes included, and the codes of a program that broke or was ended.
        int[] others = [.. Enum.GetValues<ElevatedCloseSetupExitCode>().Select(code => (int)code), 1, -1, unchecked((int)0xC0000005), unchecked((int)0xC0000409), int.MaxValue, int.MinValue];

        foreach (int code in others)
        {
            AdministratorRequest.OutcomeOf(ComponentId.Sunshine, code).ShouldBe(
                code == (int)ElevatedCloseSetupExitCode.OtherAccount ? ComponentInstallOutcome.OtherAccount : ComponentInstallOutcome.Failed);
        }
    }
}
