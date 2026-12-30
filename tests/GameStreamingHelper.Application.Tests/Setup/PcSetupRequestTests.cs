using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Setup;

/// <summary>E5e: the app and the auxiliary understand each other when the two things go in one prompt (ADR 0017, section 13).</summary>
public sealed class PcSetupRequestTests
{
    private const string Sid = "S-1-5-21-1000-2000-3000-1001";
    private static readonly SunshineFiles _files = new("a = 1\n", """{"apps":[]}""");
    private static readonly ApprovedComponent[] _components = [ApprovedComponents.Sunshine, ApprovedComponents.Rtss];

    [Fact]
    public void O_pedido_so_leva_a_conta_a_impressao_e_nomes()
    {
        string arguments = PcSetupRequest.ArgumentsFor(Sid, _components, _files, SunshineParts.Screen | SunshineParts.Log);

        arguments.ShouldBe($"set-up-pc {Sid} {_files.Fingerprint} sunshine rtss screen log");
        var order = PcSetupContract.Read(arguments.Split(' ')[1..])!;
        (order.Sid, order.Fingerprint, order.Parts).ShouldBe((Sid, _files.Fingerprint, SunshineParts.Screen | SunshineParts.Log));
        order.Programs.ShouldBe(_components);
    }

    [Fact]
    public void Sem_Sunshine_para_ver_o_pedido_diz_que_ele_e_novo()
    {
        string arguments = PcSetupRequest.ArgumentsFor(Sid, _components, seen: null, SunshineParts.All);

        arguments.ShouldBe($"set-up-pc {Sid} new sunshine rtss screen app commands rescue controller log video");
        PcSetupContract.Read(arguments.Split(' ')[1..])!.Fingerprint.ShouldBeNull();
    }

    [Fact]
    public void Nenhum_programa_tem_o_nome_de_um_ajuste() =>
        ApprovedComponents.All.Select(component => ComponentSetupContract.NameOf(component.Id))
            .Intersect(SunshineSetupContract.EachPart.Select(SunshineSetupContract.NameOf)).ShouldBeEmpty();

    [Theory]
    [InlineData()]
    [InlineData(Sid, "ABC")]
    [InlineData(Sid, "ABC", "sunshine")]
    [InlineData(Sid, "ABC", "sunshine", "rtss")]
    [InlineData(Sid, "ABC", "screen", "log")]
    [InlineData(Sid, "ABC", "sunshine", "sunshine", "screen")]
    [InlineData(Sid, "ABC", "sunshine", "screen", "screen")]
    [InlineData(Sid, "ABC", "Sunshine", "screen")]
    [InlineData(Sid, "ABC", "sunshine", "all")]
    [InlineData(Sid, "ABC", "sunshine", "screen", "")]
    [InlineData(Sid, "ABC", "playnite", "screen")]
    [InlineData(Sid, "ABC", "sunshine", "screen", @"C:\Users\Public\evil.exe")]
    // Nobody saw the files, and this run brings no Sunshine.
    [InlineData(Sid, "new", "rtss", "screen")]
    public void Qualquer_outra_coisa_e_recusada(params string[] arguments) => PcSetupContract.Read(arguments).ShouldBeNull();

    [Fact]
    public void A_resposta_leva_cada_programa_e_o_Sunshine_sem_misturar()
    {
        int?[] endings = [null, .. Enum.GetValues<SunshineSetupExitCode>().Select(code => (int?)code)];
        foreach (var outcome in Enum.GetValues<ComponentSetupOutcome>())
        {
            int programs = ComponentSetupAnswer.Of(new Dictionary<ComponentId, ComponentSetupOutcome>
            {
                [ComponentId.Sunshine] = outcome,
                [ComponentId.ViGEmBus] = ComponentSetupOutcome.Done,
                [ComponentId.Rtss] = outcome,
            });

            foreach (int? sunshine in endings)
            {
                PcSetupAnswer.Read(PcSetupAnswer.Of(programs, sunshine)).ShouldBe((programs, sunshine));
            }
        }
    }

    [Theory]
    [InlineData((int)ElevatedCloseSetupExitCode.UnsafeFolder)]
    [InlineData(59)]
    [InlineData(74)]
    [InlineData(-1)]
    public void Fim_que_nao_cabe_na_resposta_vira_falha(int sunshine) =>
        PcSetupRequest.ResultOf(_components, PcSetupAnswer.Of(ComponentSetupAnswer.Of(new Dictionary<ComponentId, ComponentSetupOutcome>()), sunshine))
            .Sunshine!.Outcome.ShouldBe(SunshineSetupOutcome.Failed);

    [Fact]
    public void O_app_entende_as_duas_metades()
    {
        int code = PcSetupAnswer.Of(
            ComponentSetupAnswer.Of(new Dictionary<ComponentId, ComponentSetupOutcome>
            {
                [ComponentId.Sunshine] = ComponentSetupOutcome.Done,
                [ComponentId.Rtss] = ComponentSetupOutcome.InUse,
            }),
            (int)SunshineSetupExitCode.StreamOn);

        var result = PcSetupRequest.ResultOf(_components, code);

        result.Programs.ShouldBe([new(ComponentInstallOutcome.Done, code), new(ComponentInstallOutcome.InUse, code)]);
        result.Sunshine.ShouldBe(new SunshineSetupResult(SunshineSetupOutcome.StreamOn, code));
    }

    [Fact]
    public void Ajuste_que_nem_foi_tentado_nao_tem_resposta() =>
        PcSetupRequest.ResultOf(_components, PcSetupAnswer.Of(ComponentSetupAnswer.Of(new Dictionary<ComponentId, ComponentSetupOutcome>()), null)).Sunshine.ShouldBeNull();

    [Fact]
    public void Recusar_o_aviso_do_Windows_vale_para_os_dois()
    {
        var result = PcSetupRequest.ResultOf(_components, null);

        result.Programs.ShouldAllBe(one => one.Outcome == ComponentInstallOutcome.NotAllowed);
        result.Programs.Count.ShouldBe(2);
        result.Sunshine!.Outcome.ShouldBe(SunshineSetupOutcome.NotAllowed);
    }

    [Fact]
    public void Nenhum_outro_codigo_de_saida_passa_por_feito()
    {
        int[] others = [.. Enum.GetValues<ElevatedCloseSetupExitCode>().Select(code => (int)code), 1, -1, unchecked((int)0xC0000005), int.MaxValue, int.MinValue];

        foreach (int code in others)
        {
            bool other = code == (int)ElevatedCloseSetupExitCode.OtherAccount;
            var result = PcSetupRequest.ResultOf(_components, code);
            result.Programs.ShouldAllBe(one => one.Outcome == (other ? ComponentInstallOutcome.OtherAccount : ComponentInstallOutcome.Failed));
            result.Sunshine!.Outcome.ShouldBe(other ? SunshineSetupOutcome.OtherAccount : SunshineSetupOutcome.Failed);
        }
    }
}
