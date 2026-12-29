using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Domain.Features;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Updates;

/// <summary>The app looks by itself and tells the person, only with no stream on (ADR 0028, section 3).</summary>
public class AppUpdateWatchTests
{
    private static readonly AppUpdate _found = new("0.3.1", 500_000, Downloaded: false);

    private readonly FakeUpdater _updater = new() { Newest = _found };
    private readonly TimerClock _clock = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly UpdateLog _log = new();
    private readonly SwitchOn _switch = new();
    private readonly List<AppUpdate> _told = [];
    private readonly AppUpdateService _service;
    private readonly AppUpdateWatch _watch;
    private bool _streamOn;

    public AppUpdateWatchTests()
    {
        _service = new AppUpdateService(_updater, () => _streamOn, _clock, _log);
        _watch = new AppUpdateWatch(_service, _switch, () => _streamOn, _clock, _log);
        _watch.Waiting += _told.Add;
    }

    [Fact]
    public async Task Acha_a_versao_nova_avisa_uma_vez_e_nao_baixa()
    {
        await RoundAsync();
        await RoundAsync();
        _clock.Advance(AppUpdateWatch.LookInterval);
        await RoundAsync();

        _told.ShouldBe([_found]);
        _updater.Looks.ShouldBe(2);
        _updater.Downloads.ShouldBe(0);
    }

    [Fact]
    public async Task Outra_versao_mais_nova_e_avisada_tambem()
    {
        await RoundAsync();
        _updater.Newest = _found with { Version = "0.3.2" };
        _clock.Advance(AppUpdateWatch.LookInterval);

        await RoundAsync();

        _told.Select(update => update.Version).ShouldBe(["0.3.1", "0.3.2"]);
    }

    [Fact]
    public async Task Versao_ja_baixada_avisa_que_so_falta_instalar()
    {
        _updater.Newest = _found with { Downloaded = true };

        await RoundAsync();

        _told.Single().Downloaded.ShouldBeTrue();
    }

    [Fact]
    public async Task Procura_uma_vez_por_dia()
    {
        _updater.Newest = null;
        await RoundAsync();

        _clock.Advance(AppUpdateWatch.LookInterval - TimeSpan.FromMinutes(1));
        await RoundAsync();
        _updater.Looks.ShouldBe(1);

        _clock.Advance(TimeSpan.FromMinutes(1));
        await RoundAsync();
        _updater.Looks.ShouldBe(2);
        _told.ShouldBeEmpty();
    }

    [Fact]
    public async Task Sem_internet_tenta_de_novo_em_uma_hora_e_nao_avisa_nada()
    {
        _updater.LookFails = new HttpRequestException();
        await RoundAsync();
        await RoundAsync();
        _updater.Looks.ShouldBe(1);

        _updater.LookFails = null;
        _clock.Advance(AppUpdateWatch.RetryInterval);
        await RoundAsync();

        _updater.Looks.ShouldBe(2);
        _told.ShouldBe([_found]);
    }

    [Fact]
    public async Task Com_transmissao_nao_procura_nem_avisa_e_o_log_fica_quieto()
    {
        _streamOn = true;

        await RoundAsync();

        _updater.Looks.ShouldBe(0);
        _told.ShouldBeEmpty();
        _log.Lines.ShouldBeEmpty();
        _service.State.ShouldBe(new AppUpdateState(AppUpdateStep.None));
    }

    [Fact]
    public async Task Versao_achada_antes_da_transmissao_nao_e_avisada_durante_ela()
    {
        await _service.LookAsync(CancellationToken.None);
        _streamOn = true;
        await RoundAsync();
        _told.ShouldBeEmpty();

        _streamOn = false;
        await RoundAsync();
        _told.ShouldBe([_found]);
    }

    [Fact]
    public async Task Com_o_interruptor_desligado_nada_acontece()
    {
        _switch.On = false;

        await RoundAsync();

        _updater.Looks.ShouldBe(0);
        _told.ShouldBeEmpty();
    }

    [Fact]
    public async Task Transmissao_que_interrompeu_o_download_faz_perguntar_de_novo_depois()
    {
        await RoundAsync();
        _updater.Hold = new TaskCompletionSource();
        Task download = _service.DownloadAsync(CancellationToken.None);
        _streamOn = true;
        _clock.Advance(AppUpdateService.StreamCheckInterval);
        await download;
        await RoundAsync();
        _told.Count.ShouldBe(1, "the stream is still on");

        _streamOn = false;
        await RoundAsync();
        await RoundAsync();

        _told.ShouldBe([_found, _found]);
        _service.State.Problem.ShouldBe(AppUpdateProblem.None);
        _updater.Looks.ShouldBe(1, "it is known which version it is");
    }

    [Fact]
    public async Task Procura_que_a_transmissao_impediu_e_feita_quando_ela_acaba()
    {
        _updater.Newest = null;
        await RoundAsync();
        _streamOn = true;
        await _service.LookAsync(CancellationToken.None);
        _service.State.Problem.ShouldBe(AppUpdateProblem.StreamOn);

        _streamOn = false;
        await RoundAsync();

        _updater.Looks.ShouldBe(2);
        _service.State.ShouldBe(new AppUpdateState(AppUpdateStep.UpToDate));
    }

    [Fact]
    public async Task Versao_que_acabou_de_nao_entrar_nao_e_avisada_de_novo()
    {
        _updater.Newest = _found with { Downloaded = true };
        _service.ReopenedFrom(_updater.CurrentVersion).ShouldBeFalse();

        await RoundAsync();

        _told.ShouldBeEmpty("the notice at the opening of the app already said it");
        _service.State.Step.ShouldBe(AppUpdateStep.Downloaded);
    }

    [Fact]
    public async Task Versao_que_a_pessoa_ja_viu_na_tela_nao_e_avisada()
    {
        await _service.LookAsync(CancellationToken.None);
        _watch.Seen(_found.Version);

        await RoundAsync();

        _told.ShouldBeEmpty();
    }

    [Fact]
    public async Task Durante_um_download_nao_procura()
    {
        await RoundAsync();
        _updater.Hold = new TaskCompletionSource();
        Task download = _service.DownloadAsync(CancellationToken.None);
        _clock.Advance(AppUpdateWatch.LookInterval);

        await RoundAsync();
        _updater.Looks.ShouldBe(1);

        _updater.Hold.SetResult();
        await download;
        await RoundAsync();
        _updater.Looks.ShouldBe(2);
    }

    [Fact]
    public async Task O_laco_espera_um_pouco_procura_e_sai_quando_o_app_fecha()
    {
        using var closing = new CancellationTokenSource();
        Task loop = _watch.RunAsync(closing.Token);
        _updater.Looks.ShouldBe(0);

        _clock.Advance(AppUpdateWatch.FirstRound);
        _updater.Looks.ShouldBe(1);

        await closing.CancelAsync();
        await loop;
    }

    [Fact]
    public async Task Uma_volta_que_quebra_nao_para_as_seguintes()
    {
        using var closing = new CancellationTokenSource();
        _switch.Broken = true;
        Task loop = _watch.RunAsync(closing.Token);
        _clock.Advance(AppUpdateWatch.FirstRound);
        _updater.Looks.ShouldBe(0);
        _log.Lines.ShouldBe(["round failed: " + nameof(InvalidOperationException)]);

        _switch.Broken = false;
        _clock.Advance(AppUpdateWatch.RoundInterval);

        _updater.Looks.ShouldBe(1);
        await closing.CancelAsync();
        await loop;
    }

    private Task RoundAsync() => _watch.RoundAsync(CancellationToken.None);

    private sealed class SwitchOn : IFeatureFlags
    {
        public bool On { get; set; } = true;

        public bool Broken { get; set; }

        public bool IsEnabled(string key) =>
            Broken ? throw new InvalidOperationException("settings gone") : key == FeatureCatalog.AppUpdatesKey && On;
    }
}
