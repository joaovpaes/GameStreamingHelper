using GameStreamingHelper.Infrastructure.CloseGame;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.CloseGame;

/// <summary>Reads task definitions built in memory with the real Task Scheduler service; nothing is
/// registered on the machine.</summary>
public sealed class ElevatedCloseTaskReaderTests
{
    private const int ExecAction = 0;
    private const string Program = @"C:\Program Files\GameStreamingHelper\GameStreamingHelper.Elevated.exe";

    [Fact]
    public void Le_o_programa_de_uma_definicao_com_uma_acao()
    {
        ReadPathOf(Program).ShouldBe(Program);
    }

    [Fact]
    public void Definicao_sem_acao_ou_com_mais_de_uma_nao_diz_programa()
    {
        ReadPathOf().ShouldBeNull();
        ReadPathOf(Program, Program).ShouldBeNull();
    }

    [Fact]
    public void Tarefa_antiga_que_o_Windows_nao_deixa_ler_conta_como_presente()
    {
        // Made by another Windows account, for instance. Failing here would lock both buttons of the screen.
        ElevatedCloseTaskReader.IsThere(() => throw new UnauthorizedAccessException()).ShouldBeTrue();
    }

    [Fact]
    public void Tarefa_antiga_que_nao_existe_nao_esta_la()
    {
        ElevatedCloseTaskReader.IsThere(() => null).ShouldBeFalse();
    }

    [Fact]
    public void Outra_falha_ao_procurar_a_tarefa_antiga_nao_vira_resposta()
    {
        Should.Throw<InvalidOperationException>(() => ElevatedCloseTaskReader.IsThere(() => throw new InvalidOperationException()));
    }

    private static string? ReadPathOf(params string[] programs)
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;
        service.Connect();
        dynamic definition = service.NewTask(0);
        foreach (string program in programs)
        {
            dynamic action = definition.Actions.Create(ExecAction);
            action.Path = program;
        }

        return ElevatedCloseTaskReader.ActionPath((object)definition);
    }
}
