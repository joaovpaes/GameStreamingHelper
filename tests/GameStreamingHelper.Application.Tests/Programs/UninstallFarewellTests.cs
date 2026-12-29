using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Programs;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Programs;

/// <summary>What the app still does when it is being uninstalled (ADR 0028, section 4).</summary>
public class UninstallFarewellTests
{
    private readonly List<string> _done = [];
    private readonly ListLog _log = new();

    [Fact]
    public async Task Devolve_o_PC_e_sai_do_inicio_do_Windows()
    {
        await NewFarewell(PutPcBackAsync).RunAsync();

        _done.ShouldBe(["pc", "startup"]);
        _log.Lines.ShouldBe(["Info uninstalling: nothing of a stream is left on the PC"]);
    }

    [Fact]
    public async Task Se_algo_nao_voltou_o_log_diz()
    {
        await NewFarewell(_ => Task.FromResult(false)).RunAsync();

        _done.ShouldBe(["startup"]);
        _log.Lines.ShouldBe(["Error uninstalling: something of a stream stayed on the PC"]);
    }

    [Fact]
    public async Task Com_outra_copia_aberta_a_sessao_e_dela()
    {
        await NewFarewell(putPcBack: null).RunAsync();

        _done.ShouldBe(["startup"]);
        _log.Lines.ShouldBe(["Info uninstalling: another copy of the app is open, and what is on the PC is left to it"]);
    }

    [Fact]
    public async Task Uma_falha_ao_devolver_o_PC_vai_ao_log_e_o_resto_segue()
    {
        await NewFarewell(_ => throw new InvalidOperationException(@"C:\Users\person")).RunAsync();

        _done.ShouldBe(["startup"]);
        _log.Lines.ShouldBe(["Error uninstalling: the PC was not put back: InvalidOperationException"]);
    }

    [Fact]
    public async Task Nao_espera_para_sempre_nem_por_quem_ignora_o_pedido_de_parar()
    {
        await NewFarewell(_ => new TaskCompletionSource<bool>().Task, TimeSpan.FromMilliseconds(20)).RunAsync().WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        _done.ShouldBe(["startup"]);
        _log.Lines.ShouldBe(["Error uninstalling: the PC was not put back: TaskCanceledException"]);
    }

    [Fact]
    public async Task Uma_falha_na_entrada_do_Windows_vai_ao_log()
    {
        await new UninstallFarewell(PutPcBackAsync, () => throw new UnauthorizedAccessException(), _log).RunAsync();

        _log.Lines[^1].ShouldBe("Warning uninstalling: the entry that starts the app with Windows stayed: UnauthorizedAccessException");
    }

    // Velopack documents 30 s for this and ends the program after that.
    [Fact]
    public void O_limite_cabe_no_tempo_do_Velopack() => UninstallFarewell.DefaultLimit.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(25));

    private UninstallFarewell NewFarewell(Func<CancellationToken, Task<bool>>? putPcBack, TimeSpan? limit = null) =>
        new(putPcBack, () => _done.Add("startup"), _log, limit);

    private Task<bool> PutPcBackAsync(CancellationToken cancellationToken)
    {
        _done.Add("pc");
        return Task.FromResult(true);
    }

    private sealed class ListLog : IDiagnosticLog
    {
        public List<string> Lines { get; } = [];

        public void Write(DiagnosticLevel level, string area, string message) => Lines.Add($"{level} {message}");

        public void Write(DiagnosticLevel level, string area, DiagnosticEvent logEvent, string message)
        {
            logEvent.ShouldBe(DiagnosticEvents.Uninstalling);
            Lines.Add($"{level} {message}");
        }
    }
}
