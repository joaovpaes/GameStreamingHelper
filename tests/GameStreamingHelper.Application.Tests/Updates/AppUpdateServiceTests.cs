using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Updates;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Updates;

/// <summary>Look, download and install, each one asked by the person, and never with a stream on (ADR 0028, section 3).</summary>
public class AppUpdateServiceTests
{
    private static readonly AppUpdate _found = new("0.3.1", 500_000, Downloaded: false);

    private readonly FakeUpdater _updater = new() { Newest = _found };
    private readonly TimerClock _clock = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly ListLog _log = new();
    private readonly List<AppUpdateStep> _steps = [];
    private bool _streamOn;

    [Fact]
    public async Task Procurar_acha_a_versao_nova_e_nao_baixa_nada()
    {
        var service = NewService();

        await service.LookAsync(CancellationToken.None);

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Available, _found));
        _steps.ShouldBe([AppUpdateStep.Looking, AppUpdateStep.Available]);
        _updater.Downloads.ShouldBe(0);
    }

    [Fact]
    public async Task Sem_versao_nova_diz_que_esta_em_dia()
    {
        _updater.Newest = null;
        var service = NewService();

        await service.LookAsync(CancellationToken.None);

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.UpToDate));
    }

    [Fact]
    public async Task Versao_que_ja_esta_no_PC_so_espera_o_clique()
    {
        _updater.Newest = _found with { Downloaded = true };
        var service = NewService();

        await service.LookAsync(CancellationToken.None);

        service.State.Step.ShouldBe(AppUpdateStep.Downloaded);
    }

    [Fact]
    public async Task Sem_internet_volta_ao_que_era_e_diz_que_nao_conseguiu()
    {
        _updater.LookFails = new HttpRequestException("no such host C:\\Users\\someone");
        var service = NewService();

        await service.LookAsync(CancellationToken.None);

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.None, Problem: AppUpdateProblem.LookFailed));
        _log.Events.ShouldBe([DiagnosticEvents.AppUpdateFailed]);
        // P11: a message can carry a folder of the person.
        _log.Lines.Single().ShouldContain(nameof(HttpRequestException));
        _log.Lines.Single().ShouldNotContain("someone");
    }

    [Fact]
    public async Task Procurar_de_novo_limpa_o_problema_anterior()
    {
        _updater.LookFails = new HttpRequestException();
        var service = NewService();
        await service.LookAsync(CancellationToken.None);
        _updater.LookFails = null;

        await service.LookAsync(CancellationToken.None);

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Available, _found));
    }

    [Fact]
    public async Task Baixar_conta_o_andamento_e_nao_instala()
    {
        var service = await FoundAsync();
        _updater.OnDownload = progress =>
        {
            progress(40);
            service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Downloading, _found, 40));
        };

        await service.DownloadAsync(CancellationToken.None);

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Downloaded, _found with { Downloaded = true }));
        _updater.RestartArguments.ShouldBeNull();
    }

    [Fact]
    public async Task Sem_ter_achado_nada_nao_ha_o_que_baixar()
    {
        await NewService().DownloadAsync(CancellationToken.None);

        _updater.Downloads.ShouldBe(0);
    }

    [Fact]
    public async Task Download_que_falha_deixa_a_versao_disponivel_para_tentar_de_novo()
    {
        var service = await FoundAsync();
        _updater.OnDownload = _ => throw new IOException("disk full");

        await service.DownloadAsync(CancellationToken.None);

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Available, _found, Problem: AppUpdateProblem.DownloadFailed));
    }

    [Fact]
    public async Task Com_transmissao_no_ar_nada_e_procurado_nem_baixado_nem_instalado()
    {
        var service = await FoundAsync();
        _streamOn = true;

        await service.LookAsync(CancellationToken.None);
        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Available, _found, Problem: AppUpdateProblem.StreamOn));
        await service.DownloadAsync(CancellationToken.None);
        _streamOn = false;
        await service.DownloadAsync(CancellationToken.None);
        _streamOn = true;

        service.Install().ShouldBeFalse();

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Downloaded, _found with { Downloaded = true }, Problem: AppUpdateProblem.StreamOn));
        _updater.Looks.ShouldBe(1);
        _updater.Downloads.ShouldBe(1);
        _updater.RestartArguments.ShouldBeNull();
    }

    [Fact]
    public async Task Transmissao_que_comeca_no_meio_para_o_download()
    {
        var service = await FoundAsync();
        _updater.Hold = new TaskCompletionSource();
        Task download = service.DownloadAsync(CancellationToken.None);
        service.State.Step.ShouldBe(AppUpdateStep.Downloading);

        _streamOn = true;
        _clock.Advance(AppUpdateService.StreamCheckInterval);
        await download.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Available, _found, Problem: AppUpdateProblem.StreamOn));
        _log.Events.ShouldNotContain(DiagnosticEvents.AppUpdateFailed);
    }

    [Fact]
    public async Task Fechar_o_app_no_meio_do_download_nao_vira_problema()
    {
        var service = await FoundAsync();
        _updater.Hold = new TaskCompletionSource();
        using var closing = new CancellationTokenSource();
        Task download = service.DownloadAsync(closing.Token);

        await closing.CancelAsync();
        await download.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Available, _found));
        _log.Events.ShouldNotContain(DiagnosticEvents.AppUpdateFailed);
    }

    [Fact]
    public async Task Dois_cliques_fazem_uma_coisa_so()
    {
        var service = await FoundAsync();
        _updater.Hold = new TaskCompletionSource();
        Task first = service.DownloadAsync(CancellationToken.None);

        await service.DownloadAsync(CancellationToken.None);
        await service.LookAsync(CancellationToken.None);
        service.Install().ShouldBeFalse();
        _updater.Hold.SetResult();
        await first;

        _updater.Downloads.ShouldBe(1);
        _updater.Looks.ShouldBe(1);
        service.State.Step.ShouldBe(AppUpdateStep.Downloaded);
    }

    [Fact]
    public async Task Instalar_espera_o_app_fechar_e_leva_a_versao_de_onde_ele_saiu()
    {
        var service = await FoundAsync();
        await service.DownloadAsync(CancellationToken.None);

        service.Install().ShouldBeTrue();

        _updater.RestartArguments.ShouldBe(UpdateArguments.UpdatedFrom("0.3.0"));
        service.State.Step.ShouldBe(AppUpdateStep.Installing);
        service.Install().ShouldBeFalse();
    }

    [Fact]
    public async Task Sem_baixar_nao_instala()
    {
        var service = await FoundAsync();

        service.Install().ShouldBeFalse();

        _updater.RestartArguments.ShouldBeNull();
    }

    [Fact]
    public async Task Instalador_que_nao_abre_deixa_o_app_aberto_e_avisa()
    {
        var service = await FoundAsync();
        await service.DownloadAsync(CancellationToken.None);
        _updater.InstallFails = new FileNotFoundException();

        service.Install().ShouldBeFalse();

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.Downloaded, _found with { Downloaded = true }, Problem: AppUpdateProblem.NotInstalled));
        _updater.InstallFails = null;
        service.Install().ShouldBeTrue();
    }

    [Fact]
    public void App_que_reabre_na_versao_nova_conta_que_atualizou()
    {
        var service = NewService();

        service.ReopenedFrom("0.2.9").ShouldBeTrue();

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.None));
        _log.Events.ShouldBe([DiagnosticEvents.AppUpdate]);
    }

    [Fact]
    public void App_que_reabre_na_mesma_versao_conta_que_a_nova_nao_entrou()
    {
        var service = NewService();

        service.ReopenedFrom("0.3.0").ShouldBeFalse();

        service.State.ShouldBe(new AppUpdateState(AppUpdateStep.None, Problem: AppUpdateProblem.NotInstalled));
        _log.Events.ShouldBe([DiagnosticEvents.AppUpdateFailed]);
    }

    private async Task<AppUpdateService> FoundAsync()
    {
        var service = NewService();
        await service.LookAsync(CancellationToken.None);
        return service;
    }

    private AppUpdateService NewService()
    {
        var service = new AppUpdateService(_updater, () => _streamOn, _clock, _log);
        service.Changed += () => _steps.Add(service.State.Step);
        return service;
    }

    private sealed class FakeUpdater : IAppUpdater
    {
        public string CurrentVersion => "0.3.0";

        public AppUpdate? Newest { get; set; }

        public Exception? LookFails { get; set; }

        public Exception? InstallFails { get; set; }

        /// <summary>Keeps the download going until it is set.</summary>
        public TaskCompletionSource? Hold { get; set; }

        public Action<Action<int>> OnDownload { get; set; } = _ => { };

        public int Looks { get; private set; }

        public int Downloads { get; private set; }

        public IReadOnlyList<string>? RestartArguments { get; private set; }

        public Task<AppUpdate?> LookAsync(CancellationToken cancellationToken)
        {
            Looks++;
            return LookFails is null ? Task.FromResult(Newest) : Task.FromException<AppUpdate?>(LookFails);
        }

        public async Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken)
        {
            Downloads++;
            OnDownload(progress);
            if (Hold is not null)
            {
                await Hold.Task.WaitAsync(cancellationToken);
            }
        }

        public void InstallOnceClosed(IReadOnlyList<string> restartArguments)
        {
            if (InstallFails is not null)
            {
                throw InstallFails;
            }

            RestartArguments = restartArguments;
        }
    }

    private sealed class ListLog : IDiagnosticLog
    {
        public List<string> Lines { get; } = [];

        public List<DiagnosticEvent> Events { get; } = [];

        public void Write(DiagnosticLevel level, string area, string message) => Lines.Add(message);

        public void Write(DiagnosticLevel level, string area, DiagnosticEvent logEvent, string message)
        {
            Events.Add(logEvent);
            Lines.Add(message);
        }
    }
}
