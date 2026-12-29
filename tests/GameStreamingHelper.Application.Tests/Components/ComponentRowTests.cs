using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Components;

/// <summary>E21d: what each row of the Programs card says and offers.</summary>
public sealed class ComponentRowTests
{
    [Theory]
    [InlineData(ComponentStanding.Missing, ComponentStep.Idle, null, ComponentAction.Install, false)]
    [InlineData(ComponentStanding.Missing, ComponentStep.Downloaded, null, ComponentAction.Install, false)]
    [InlineData(ComponentStanding.Missing, ComponentStep.Downloading, "Downloading", ComponentAction.Install, false)]
    [InlineData(ComponentStanding.Missing, ComponentStep.Installing, "Installing", ComponentAction.Install, false)]
    [InlineData(ComponentStanding.Old, ComponentStep.Idle, "Old", ComponentAction.Download, true)]
    [InlineData(ComponentStanding.Old, ComponentStep.Downloading, "Downloading", ComponentAction.Download, true)]
    [InlineData(ComponentStanding.Old, ComponentStep.Downloaded, "Downloaded", ComponentAction.Update, true)]
    [InlineData(ComponentStanding.Old, ComponentStep.Installing, "Installing", ComponentAction.Update, true)]
    [InlineData(ComponentStanding.ByHand, ComponentStep.Idle, "ByHand", ComponentAction.None, true)]
    [InlineData(ComponentStanding.Unreadable, ComponentStep.Idle, "Unreadable", ComponentAction.None, true)]
    [InlineData(ComponentStanding.Ready, ComponentStep.Idle, null, ComponentAction.None, true)]
    public void Falta_instala_num_clique_e_atualizar_sao_dois(
        ComponentStanding standing, ComponentStep step, string? sentence, ComponentAction action, bool installed)
    {
        var state = new ComponentState(ComponentId.Sunshine, standing, "1.0", step);

        ComponentRow.For(state, busy: false).ShouldBe(new ComponentRow(sentence, action, action != ComponentAction.None, installed));
        ComponentRow.For(state, busy: true).ShouldBe(new ComponentRow(sentence, action, CanClick: false, installed));
    }

    [Theory]
    [InlineData(ComponentId.Rtss, ComponentProblem.ProgramOpen, "ProgramOpen")]
    [InlineData(ComponentId.Playnite, ComponentProblem.ProgramOpen, "ProgramOpen.Playnite")]
    [InlineData(ComponentId.Playnite, ComponentProblem.DownloadFailed, "DownloadFailed")]
    [InlineData(ComponentId.Sunshine, ComponentProblem.SiteOut, "SiteOut")]
    [InlineData(ComponentId.Rtss, ComponentProblem.SiteOut, "SiteOut.Rtss")]
    public void O_problema_vem_antes_do_resto_e_da_para_tentar_de_novo(ComponentId id, ComponentProblem problem, string sentence)
    {
        var state = new ComponentState(id, ComponentStanding.Missing, null, ComponentStep.Downloaded, Problem: problem);

        ComponentRow.For(state, busy: false).ShouldBe(new ComponentRow(sentence, ComponentAction.Install, CanClick: true, Installed: false));
    }

    [Fact]
    public void Playnite_portatil_tem_explicacao_propria() =>
        ComponentRow.For(new ComponentState(ComponentId.Playnite, ComponentStanding.ByHand, "10.1"), busy: false).Sentence.ShouldBe("ByHand.Playnite");

    [Fact]
    public void Sunshine_recem_instalado_leva_a_pagina_dele()
    {
        var state = new ComponentState(ComponentId.Sunshine, ComponentStanding.Ready, "1.0", JustArrived: true);

        ComponentRow.For(state, busy: false).ShouldBe(new ComponentRow("JustArrived.Sunshine", ComponentAction.Open, CanClick: true, Installed: true));
        ComponentRow.For(state with { RestartNeeded = true }, busy: false).ShouldBe(
            new ComponentRow("RestartNeeded", ComponentAction.None, CanClick: false, Installed: true), "the page only opens after the restart");
        ComponentRow.For(state with { Id = ComponentId.Rtss }, busy: false).ShouldBe(
            new ComponentRow(null, ComponentAction.None, CanClick: false, Installed: true));
    }
}
