using GameStreamingHelper.Domain.Components;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Components;

/// <summary>E21a: where each program stands against the approved version (docs/adr/0027, section "Decisão").</summary>
public sealed class ComponentRuleTests
{
    [Theory]
    [InlineData("1.21.442", "1.22.0", ComponentStanding.Old)]
    [InlineData("10.9", "10.68", ComponentStanding.Old)]
    [InlineData("2025.924.154138", "2026.914.233613", ComponentStanding.Old)]
    [InlineData("1.22.0", "1.22.0", ComponentStanding.Ready)]
    [InlineData("1.22", "1.22.0", ComponentStanding.Ready)]
    [InlineData("1.22.0.0", "1.22.0", ComponentStanding.Ready)]
    [InlineData("v10.68", "10.68", ComponentStanding.Ready)]
    [InlineData("10.70", "10.68", ComponentStanding.Ready)]
    [InlineData("7.3.8 Beta 2", "7.3.7", ComponentStanding.Ready)]
    public void A_versao_instalada_e_comparada_numero_a_numero(string installed, string approved, ComponentStanding expected) =>
        ComponentRule.StandingOf(new InstalledComponent(installed), approved).ShouldBe(expected);

    // E5b: a program newer than the tested one is only told about.
    [Theory]
    [InlineData("1.22.1", "1.22.0", true)]
    [InlineData("1.22", "1.22.0", false)]
    [InlineData("1.21.442", "1.22.0", false)]
    [InlineData("dev", "1.22.0", false)]
    [InlineData(null, "1.22.0", false)]
    public void Diz_quando_a_versao_e_mais_nova_que_a_testada(string? installed, string approved, bool expected) =>
        ComponentRule.IsNewer(installed, approved).ShouldBe(expected);

    [Fact]
    public void Sem_o_programa_ele_falta() => ComponentRule.StandingOf(null, "1.22.0").ShouldBe(ComponentStanding.Missing);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("dev")]
    [InlineData("99999999999.1")]
    public void Versao_que_nao_da_para_ler_nunca_vira_atualizacao(string? installed) =>
        ComponentRule.StandingOf(new InstalledComponent(installed), "1.22.0").ShouldBe(ComponentStanding.Unreadable);

    [Theory]
    [InlineData("1.21.0", ComponentStanding.ByHand)]
    [InlineData("1.22.0", ComponentStanding.Ready)]
    [InlineData("1.23.0", ComponentStanding.Ready)]
    [InlineData(null, ComponentStanding.Unreadable)]
    public void Instalado_de_um_jeito_que_o_app_nao_atualiza_fica_com_a_pessoa(string? installed, ComponentStanding expected) =>
        ComponentRule.StandingOf(new InstalledComponent(installed, CanUpdate: false), "1.22.0").ShouldBe(expected);
}
