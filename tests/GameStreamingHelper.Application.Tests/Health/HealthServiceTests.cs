using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Tests.Updates;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Health;

/// <summary>E5c (ADR 0027, decision of E5): when the PC is checked, and what a click does.</summary>
public sealed class HealthServiceTests : IDisposable
{
    private static readonly HealthItem _closed = new(HealthSubject.Rtss, HealthLevel.Attention, HealthFinding.RtssClosed, HealthFix.StartRtss);
    private static readonly HealthItem _ready = new(HealthSubject.Rtss, HealthLevel.Ok, HealthFinding.RtssReady);

    private readonly TimerClock _time = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly UpdateLog _log = new();
    private readonly HealthService _service;
    private readonly List<HealthState> _seen = [];
    private HealthItem _found = _closed;
    private Func<HealthItem, Task<HealthAnswer>> _fix = _ => Task.FromResult(HealthAnswer.None);
    private int _reads;
    private bool _streamOn;

    public HealthServiceTests()
    {
        _service = new HealthService(
            _ =>
            {
                _reads++;
                return Task.FromResult<IReadOnlyList<HealthItem>>([_found]);
            },
            (item, _) => _fix(item),
            () => _streamOn,
            _time,
            _log);
        _service.Changed += () => _seen.Add(_service.State);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _service.Dispose();

    [Fact]
    public async Task Antes_da_primeira_conferencia_nao_ha_nada_a_dizer()
    {
        _service.State.Items.ShouldBeNull();
        _service.State.Attention.ShouldBeEmpty();

        await _service.CheckAsync(Token);

        _service.State.Items.ShouldBe([_closed]);
        _service.State.Attention.ShouldBe([_closed]);
    }

    // P1, P13.
    [Fact]
    public async Task Durante_a_transmissao_nada_e_lido_nem_mudado()
    {
        _streamOn = true;

        await _service.CheckAsync(Token);
        await _service.FixAsync(_closed, Token);

        _reads.ShouldBe(0);
        _service.State.ShouldBe(new HealthState(IsWaiting: true, Answered: HealthSubject.Rtss, Answer: HealthAnswer.StreamOn));
        _log.Lines.ShouldBeEmpty("nothing was done");
    }

    [Fact]
    public async Task O_conserto_mostra_que_trabalha_e_confere_de_novo()
    {
        await _service.CheckAsync(Token);
        _seen.Clear();
        _fix = item =>
        {
            item.ShouldBe(_closed);
            _found = _ready;
            return Task.FromResult(HealthAnswer.None);
        };

        await _service.FixAsync(_closed, Token);

        _seen[0].Fixing.ShouldBe(HealthSubject.Rtss);
        _service.State.Items.ShouldBe([_ready]);
        _service.State.Fixing.ShouldBeNull();
        _service.State.Answer.ShouldBe(HealthAnswer.None);
        _log.Lines.ShouldBe(["RtssClosed: StartRtss ended (None)"]);
    }

    [Fact]
    public async Task O_conserto_que_falha_diz_que_falhou_e_pode_ser_tentado_de_novo()
    {
        _fix = _ => throw new IOException(@"C:\Users\someone");

        await _service.FixAsync(_closed, Token);

        (_service.State.Answered, _service.State.Answer).ShouldBe((HealthSubject.Rtss, HealthAnswer.Failed));
        _log.Lines.ShouldHaveSingleItem().ShouldNotContain("Users");

        _fix = _ => Task.FromResult(HealthAnswer.NotAllowed);
        await _service.FixAsync(_closed, Token);

        _service.State.Answer.ShouldBe(HealthAnswer.NotAllowed);
    }

    [Fact]
    public async Task Um_segundo_clique_enquanto_trabalha_nao_faz_nada()
    {
        var working = new TaskCompletionSource<HealthAnswer>();
        int runs = 0;
        _fix = _ =>
        {
            runs++;
            return working.Task;
        };

        var first = _service.FixAsync(_closed, Token);
        await _service.FixAsync(_closed, Token);
        working.SetResult(HealthAnswer.None);
        await first;

        runs.ShouldBe(1);
    }

    [Fact]
    public async Task Fechar_o_app_no_meio_nao_vira_resposta()
    {
        using var closing = new CancellationTokenSource();
        _fix = async _ =>
        {
            await closing.CancelAsync();
            throw new OperationCanceledException(closing.Token);
        };

        await Should.ThrowAsync<OperationCanceledException>(() => _service.FixAsync(_closed, closing.Token));

        _service.State.Fixing.ShouldBeNull();
        _service.State.Answer.ShouldBe(HealthAnswer.None);
    }

    [Fact]
    public async Task Depois_da_transmissao_espera_o_PC_voltar_ao_que_era()
    {
        _streamOn = true;
        var check = _service.CheckAfterStreamAsync(Token);
        _reads.ShouldBe(0, "it is left alone at first");

        _time.Advance(HealthService.AfterStream);
        await Eventually(() => _service.State.IsWaiting);
        _streamOn = false;
        await AdvanceUntil(() => check.IsCompleted);

        _reads.ShouldBe(1);
        _service.State.IsWaiting.ShouldBeFalse();
    }

    [Fact]
    public async Task Se_outra_transmissao_comecou_a_conferencia_fica_para_a_proxima()
    {
        _streamOn = true;

        var check = _service.CheckAfterStreamAsync(Token);
        await AdvanceUntil(() => check.IsCompleted);

        _reads.ShouldBe(0);
    }

    private async Task AdvanceUntil(Func<bool> condition) => await Eventually(() =>
    {
        _time.Advance(HealthService.AfterStream);
        return condition();
    });

    private static async Task Eventually(Func<bool> condition)
    {
        var limit = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            (DateTime.UtcNow < limit).ShouldBeTrue("waited 30 s");
            await Task.Delay(5, Token);
        }
    }
}
