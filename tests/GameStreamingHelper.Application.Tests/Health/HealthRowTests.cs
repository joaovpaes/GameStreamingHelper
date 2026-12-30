using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Health;

/// <summary>E5c: the button of each line of the Health screen, and what it says about the last click.</summary>
public sealed class HealthRowTests
{
    private static readonly HealthState _quiet = new([]);

    [Theory]
    [InlineData(HealthFix.InstallProgram, HealthFinding.RtssMissing, HealthLevel.Attention, null, "Install")]
    [InlineData(HealthFix.InstallProgram, HealthFinding.SunshineOld, HealthLevel.Attention, "2025.1.1", "Update")]
    [InlineData(HealthFix.InstallExtension, HealthFinding.ExtensionMissing, HealthLevel.Attention, null, "Install")]
    [InlineData(HealthFix.InstallExtension, HealthFinding.ExtensionOld, HealthLevel.Attention, null, "Update")]
    [InlineData(HealthFix.SetUpSunshine, HealthFinding.LogShort, HealthLevel.Attention, null, "See")]
    [InlineData(HealthFix.OpenSunshinePage, HealthFinding.AppsMissing, HealthLevel.Attention, null, "OpenPage")]
    [InlineData(HealthFix.OpenPlaynite, HealthFinding.PlayniteNotSetUp, HealthLevel.Attention, null, "OpenPlaynite")]
    [InlineData(HealthFix.OpenWindowsUpdate, HealthFinding.WindowsOld, HealthLevel.Attention, null, "OpenUpdate")]
    [InlineData(HealthFix.AllowAdministrator, HealthFinding.AdministratorOptional, HealthLevel.Info, null, "Allow")]
    [InlineData(HealthFix.AllowAdministrator, HealthFinding.AdministratorBroken, HealthLevel.Attention, null, "Fix")]
    [InlineData(HealthFix.StartRtss, HealthFinding.RtssClosed, HealthLevel.Attention, null, "Fix")]
    [InlineData(HealthFix.AllowRtss, HealthFinding.RtssNotAllowed, HealthLevel.Attention, null, "Fix")]
    [InlineData(HealthFix.UseSunshineLog, HealthFinding.LogNotSet, HealthLevel.Attention, null, "Fix")]
    public void O_botao_diz_o_que_faz(HealthFix fix, HealthFinding finding, HealthLevel level, string? detail, string expected)
    {
        var row = HealthRow.For(new HealthItem(HealthSubject.Rtss, level, finding, fix, Detail: detail), _quiet, program: null, busy: false);

        row.ShouldBe(new HealthRow(fix, expected, CanClick: true, Note: null));
    }

    [Fact]
    public void Sem_o_que_fazer_nao_ha_botao() =>
        HealthRow.For(Item(HealthFix.None), _quiet, program: null, busy: false).ShouldBe(new HealthRow(HealthFix.None, null, CanClick: false, null));

    [Fact]
    public void Enquanto_algo_anda_os_botoes_esperam()
    {
        var item = Item(HealthFix.StartRtss);

        HealthRow.For(item, _quiet, null, busy: true).CanClick.ShouldBeFalse();
        HealthRow.For(item, _quiet with { Fixing = HealthSubject.Hdr }, null, busy: false).ShouldBe(new HealthRow(HealthFix.StartRtss, "Fix", false, null));
        HealthRow.For(item, _quiet with { Fixing = HealthSubject.Rtss }, null, busy: false).Note.ShouldBe("Health.Fixing");
    }

    [Fact]
    public void A_resposta_fica_na_linha_em_que_se_clicou()
    {
        var state = _quiet with { Answered = HealthSubject.Rtss, Answer = HealthAnswer.RtssDidNotOpen };

        HealthRow.For(Item(HealthFix.StartRtss), state, null, busy: false).Note.ShouldBe("Health.Answer.RtssDidNotOpen");
        HealthRow.For(Item(HealthFix.StartRtss) with { Subject = HealthSubject.Hdr }, state, null, busy: false).Note.ShouldBeNull();
        HealthRow.For(Item(HealthFix.StartRtss), state with { Answer = HealthAnswer.None }, null, busy: false).Note.ShouldBeNull();
    }

    // The words of the "Programs" card: the download, the problem, what is left for the person to do.
    [Fact]
    public void Um_programa_fala_por_si()
    {
        var item = Item(HealthFix.InstallProgram);
        var state = _quiet with { Fixing = HealthSubject.Rtss };
        var program = new ComponentState(ComponentId.Rtss, ComponentStanding.Missing, null);

        Note(program).ShouldBe("Health.Fixing");
        Note(program with { Step = ComponentStep.Downloading, Percent = 40 }).ShouldBe("Component.Row.Downloading");
        Note(program with { Problem = ComponentProblem.ProgramOpen }).ShouldBe("Component.Row.ProgramOpen");
        Note(program with { Standing = ComponentStanding.Ready, RestartNeeded = true }).ShouldBe("Component.Row.RestartNeeded");
        HealthRow.For(item, _quiet, program with { Standing = ComponentStanding.Old }, busy: false).Note.ShouldBeNull("the line already says it");

        string? Note(ComponentState now) => HealthRow.For(item, state, now, busy: true).Note;
    }

    [Fact]
    public void Um_Sunshine_que_acabou_de_chegar_leva_a_pagina_dele()
    {
        var arrived = new ComponentState(ComponentId.Sunshine, ComponentStanding.Ready, "1") { JustArrived = true };

        HealthRow.For(new HealthItem(HealthSubject.Sunshine, HealthLevel.Ok, HealthFinding.SunshineReady), _quiet, arrived, busy: false)
            .ShouldBe(new HealthRow(HealthFix.OpenSunshinePage, "OpenPage", CanClick: true, "Component.Row.JustArrived.Sunshine"));
    }

    [Fact]
    public void O_aviso_do_alto_da_preferencia_ao_que_um_clique_resolve()
    {
        var byHand = Item(HealthFix.None);
        var byClick = Item(HealthFix.StartRtss);
        var fine = new HealthItem(HealthSubject.Playnite, HealthLevel.Info, HealthFinding.PlayniteOld, HealthFix.InstallProgram);

        HealthRow.First(new HealthState([fine, byHand, byClick])).ShouldBe(byClick);
        HealthRow.First(new HealthState([fine, byHand])).ShouldBe(byHand);
        HealthRow.First(new HealthState([fine])).ShouldBeNull();
        HealthRow.First(new HealthState()).ShouldBeNull();
    }

    private static HealthItem Item(HealthFix fix) => new(HealthSubject.Rtss, HealthLevel.Attention, HealthFinding.RtssClosed, fix);
}
