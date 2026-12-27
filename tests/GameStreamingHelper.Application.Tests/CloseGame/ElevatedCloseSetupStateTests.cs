using GameStreamingHelper.Application.CloseGame;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.CloseGame;

public sealed class ElevatedCloseSetupStateTests
{
    [Fact]
    public void Nada_instalado_numa_conta_de_administrador()
    {
        Facts(installed: false, task: false).Decide().ShouldBe(ElevatedCloseSetupState.NotAllowed);
    }

    [Fact]
    public void Instalado_e_igual_ao_do_app()
    {
        Facts(installed: true, task: true, same: true).Decide().ShouldBe(ElevatedCloseSetupState.Allowed);
    }

    [Fact]
    public void Instalado_mas_diferente_do_app_pede_atualizar()
    {
        Facts(installed: true, task: true, same: false).Decide().ShouldBe(ElevatedCloseSetupState.Outdated);
    }

    [Fact]
    public void Instalado_sem_o_auxiliar_ao_lado_do_app_continua_permitido()
    {
        Facts(bundled: false, installed: true, task: true, same: false).Decide().ShouldBe(ElevatedCloseSetupState.Allowed);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Copia_ou_tarefa_que_sumiu_e_avisada(bool installed, bool task)
    {
        Facts(installed: installed, task: task).Decide().ShouldBe(ElevatedCloseSetupState.Removed);
    }

    [Theory]
    [InlineData(ElevatedCloseTaskTarget.Other, true)]
    [InlineData(ElevatedCloseTaskTarget.Other, false)]
    public void Tarefa_que_nao_aponta_para_a_copia_atual_pede_reinstalar(ElevatedCloseTaskTarget target, bool installed)
    {
        Facts(installed: installed, task: true, same: true, target: target).Decide().ShouldBe(ElevatedCloseSetupState.NeedsReinstall);
    }

    [Fact]
    public void Conta_sem_administrador()
    {
        Facts(admin: false).Decide().ShouldBe(ElevatedCloseSetupState.NotAdminAccount);
    }

    [Fact]
    public void Conta_sem_administrador_mas_ja_permitido_segue_permitido()
    {
        Facts(admin: false, installed: true, task: true, same: true).Decide().ShouldBe(ElevatedCloseSetupState.Allowed);
    }

    [Fact]
    public void Sem_o_auxiliar_ao_lado_do_app()
    {
        Facts(bundled: false).Decide().ShouldBe(ElevatedCloseSetupState.AuxiliaryMissing);
    }

    // ADR 0017, section 10: the permission given under the app's old name.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Permissao_do_nome_antigo_pede_para_reinstalar(bool installed, bool task)
    {
        Facts(installed: installed, task: task, same: true, oldTask: true).Decide().ShouldBe(ElevatedCloseSetupState.NeedsReinstall);
    }

    [Fact]
    public void Permissao_nova_que_funciona_com_a_antiga_ainda_no_PC_pede_para_atualizar()
    {
        // The app works; allowing again takes the old task away.
        Facts(installed: true, task: true, same: true, oldTask: true).Decide().ShouldBe(ElevatedCloseSetupState.Outdated);
    }

    [Fact]
    public void Permissao_antiga_numa_conta_sem_administrador_ainda_pode_ser_removida()
    {
        Facts(admin: false, oldTask: true).Decide().ShouldBe(ElevatedCloseSetupState.NeedsReinstall);
    }

    [Theory]
    [InlineData(false, ElevatedCloseSetupState.AuxiliaryMissing)]
    [InlineData(true, ElevatedCloseSetupState.Allowed)]
    public void Permissao_antiga_sem_o_auxiliar_ao_lado_do_app_nao_oferece_o_que_vai_falhar(bool allowed, ElevatedCloseSetupState expected)
    {
        // Updating and reinstalling both start that file.
        Facts(bundled: false, installed: allowed, task: allowed, oldTask: true).Decide().ShouldBe(expected);
    }

    private static ElevatedCloseSetupFacts Facts(
        bool admin = true, bool bundled = true, bool installed = false, bool task = false, bool same = false,
        ElevatedCloseTaskTarget target = ElevatedCloseTaskTarget.Current, bool oldTask = false) =>
        new(admin, bundled, installed, task, same, target, oldTask);
}
