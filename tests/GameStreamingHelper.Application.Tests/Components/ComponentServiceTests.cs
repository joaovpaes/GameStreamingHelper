using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Components;

/// <summary>E21b: the programs of the approved list are downloaded and installed only when asked, and never with a stream on.</summary>
public sealed class ComponentServiceTests
{
    private readonly FakeInstalled _installed = [];
    private readonly FakeDownloads _downloads = new();
    private readonly FakeInstaller _forThePerson;
    private readonly FakeInstaller _forThePc;
    private readonly TimerClock _clock = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly UpdateLog _log = new();
    private readonly List<ComponentState> _seen = [];
    private bool _streamOn;

    public ComponentServiceTests()
    {
        _forThePerson = new FakeInstaller(_installed);
        _forThePc = new FakeInstaller(_installed);
    }

    [Fact]
    public void Olhar_diz_em_que_pe_esta_cada_um_e_nao_baixa_nada()
    {
        _installed[ComponentId.Sunshine] = new InstalledComponent("2026.906.222525");
        _installed[ComponentId.Rtss] = new InstalledComponent(ApprovedComponents.Rtss.Version);
        _downloads.Here.Add(ComponentId.Sunshine);

        var service = NewService();

        service.All.ShouldBe(
        [
            new ComponentState(ComponentId.Playnite, ComponentStanding.Missing, null),
            new ComponentState(ComponentId.Sunshine, ComponentStanding.Old, "2026.906.222525", ComponentStep.Downloaded),
            new ComponentState(ComponentId.ViGEmBus, ComponentStanding.Missing, null),
            new ComponentState(ComponentId.Rtss, ComponentStanding.Ready, ApprovedComponents.Rtss.Version),
        ]);
        _downloads.Downloaded.ShouldBeEmpty();
        _downloads.Deleted.ShouldBe([ComponentId.Playnite, ComponentId.ViGEmBus, ComponentId.Rtss], "whatever is there is of no use");
    }

    [Fact]
    public async Task O_que_falta_a_pessoa_fazer_nao_some_ao_olhar_de_novo()
    {
        _forThePc.Results[ComponentId.ViGEmBus] = new ComponentInstallResult(ComponentInstallOutcome.RestartNeeded, 3010);
        var service = NewService();
        await service.InstallAsync([ComponentId.Sunshine, ComponentId.ViGEmBus], CancellationToken.None);

        service.Look();

        Of(service, ComponentId.Sunshine).JustArrived.ShouldBeTrue();
        Of(service, ComponentId.ViGEmBus).RestartNeeded.ShouldBeTrue();

        _installed.Remove(ComponentId.Sunshine);
        service.Look();
        Of(service, ComponentId.Sunshine).ShouldBe(new ComponentState(ComponentId.Sunshine, ComponentStanding.Missing, null), "removed by the person");
    }

    [Fact]
    public async Task Atualizar_um_que_ja_estava_nao_e_novidade()
    {
        _installed[ComponentId.Sunshine] = new InstalledComponent("2026.906.222525");
        var service = NewService();

        await service.InstallAsync([ComponentId.Sunshine], CancellationToken.None);

        Of(service, ComponentId.Sunshine).ShouldBe(new ComponentState(ComponentId.Sunshine, ComponentStanding.Ready, ApprovedComponents.Sunshine.Version));
    }

    [Fact]
    public async Task O_ultimo_aviso_de_mudanca_vem_com_o_servico_livre()
    {
        var service = NewService();
        bool busy = true;
        service.Changed += () => busy = service.IsBusy;

        service.Look();
        busy.ShouldBeFalse("the buttons come back by this notice");
        busy = true;
        await service.DownloadAsync(ComponentId.Playnite, CancellationToken.None);

        busy.ShouldBeFalse();
    }

    [Fact]
    public async Task Baixar_conta_o_andamento_e_nao_instala()
    {
        var service = NewService();
        _downloads.OnDownload = progress =>
        {
            progress(40);
            Of(service, ComponentId.Playnite).ShouldBe(
                new ComponentState(ComponentId.Playnite, ComponentStanding.Missing, null, ComponentStep.Downloading, 40));
            service.IsBusy.ShouldBeTrue();
        };

        await service.DownloadAsync(ComponentId.Playnite, CancellationToken.None);

        Of(service, ComponentId.Playnite).Step.ShouldBe(ComponentStep.Downloaded);
        service.IsBusy.ShouldBeFalse();
        _forThePerson.Runs.ShouldBeEmpty();
    }

    [Fact]
    public async Task Instalar_baixa_o_que_falta_instala_e_joga_o_arquivo_fora()
    {
        var service = NewService();
        _downloads.Deleted.Clear();

        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);

        Of(service, ComponentId.Playnite).ShouldBe(new ComponentState(ComponentId.Playnite, ComponentStanding.Ready, ApprovedComponents.Playnite.Version, JustArrived: true));
        _seen.Where(state => state.Id == ComponentId.Playnite).Select(state => state.Step).Distinct()
            .ShouldBe([ComponentStep.Idle, ComponentStep.Downloading, ComponentStep.Downloaded, ComponentStep.Installing]);
        _downloads.Deleted.ShouldBe([ComponentId.Playnite]);
        _forThePc.Runs.ShouldBeEmpty();
    }

    [Fact]
    public async Task O_que_ja_foi_baixado_nao_e_baixado_de_novo()
    {
        _downloads.Here.Add(ComponentId.Playnite);
        var service = NewService();

        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);

        _downloads.Downloaded.ShouldBeEmpty();
        Of(service, ComponentId.Playnite).Standing.ShouldBe(ComponentStanding.Ready);
    }

    [Fact]
    public async Task Os_que_pedem_administrador_vao_juntos_num_pedido_so()
    {
        var service = NewService();

        await service.InstallAsync([.. Enum.GetValues<ComponentId>()], CancellationToken.None);

        _forThePerson.Runs.ShouldHaveSingleItem().ShouldBe([ComponentId.Playnite]);
        _forThePc.Runs.ShouldHaveSingleItem().ShouldBe([ComponentId.Sunshine, ComponentId.ViGEmBus, ComponentId.Rtss]);
        service.All.ShouldAllBe(state => state.Standing == ComponentStanding.Ready);
    }

    [Fact]
    public async Task O_que_esta_pronto_ou_so_a_pessoa_atualiza_nao_e_tocado()
    {
        _installed[ComponentId.Sunshine] = new InstalledComponent("2025.924.154138", CanUpdate: false);
        _installed[ComponentId.ViGEmBus] = new InstalledComponent(null);
        _installed[ComponentId.Rtss] = new InstalledComponent("99.0");
        var service = NewService();

        await service.InstallAsync([ComponentId.Sunshine, ComponentId.ViGEmBus, ComponentId.Rtss], CancellationToken.None);

        _downloads.Downloaded.ShouldBeEmpty();
        _forThePc.Runs.ShouldBeEmpty();
    }

    [Fact]
    public async Task Antes_de_olhar_o_PC_nada_e_instalado()
    {
        var service = new ComponentService(_installed, _downloads, _forThePerson, _forThePc, () => _streamOn, _clock, _log);

        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);

        service.All.ShouldBeEmpty();
        _downloads.Downloaded.ShouldBeEmpty();
    }

    [Fact]
    public async Task Arquivo_diferente_do_aprovado_nao_e_instalado()
    {
        _downloads.Wrong.Add(ComponentId.Playnite);
        var service = NewService();

        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);

        Of(service, ComponentId.Playnite).ShouldBe(
            new ComponentState(ComponentId.Playnite, ComponentStanding.Missing, null, Problem: ComponentProblem.WrongFile));
        _forThePerson.Runs.ShouldBeEmpty();
        _log.Events.ShouldBe([DiagnosticEvents.ComponentFailed]);
    }

    [Fact]
    public async Task Sem_internet_diz_que_nao_conseguiu_e_os_outros_seguem()
    {
        bool first = true;
        _downloads.OnDownload = _ =>
        {
            if (first)
            {
                first = false;
                throw new HttpRequestException("no such host C:\\Users\\someone");
            }
        };
        var service = NewService();

        await service.InstallAsync([ComponentId.Playnite, ComponentId.ViGEmBus], CancellationToken.None);

        Of(service, ComponentId.Playnite).Problem.ShouldBe(ComponentProblem.DownloadFailed);
        Of(service, ComponentId.ViGEmBus).Standing.ShouldBe(ComponentStanding.Ready);
        // P11: a message can carry a folder of the person.
        string failure = _log.Lines.Single(line => line.Contains(nameof(HttpRequestException), StringComparison.Ordinal));
        failure.ShouldNotContain("someone");
    }

    [Fact]
    public async Task Site_fora_do_ar_e_dito_como_do_site_e_os_outros_seguem()
    {
        _downloads.SiteOut.Add(ComponentId.Rtss);
        var service = NewService();

        await service.InstallAsync([ComponentId.ViGEmBus, ComponentId.Rtss], CancellationToken.None);

        Of(service, ComponentId.Rtss).ShouldBe(
            new ComponentState(ComponentId.Rtss, ComponentStanding.Missing, null, Problem: ComponentProblem.SiteOut));
        Of(service, ComponentId.ViGEmBus).Standing.ShouldBe(ComponentStanding.Ready);
        _forThePc.Runs.ShouldHaveSingleItem().ShouldBe([ComponentId.ViGEmBus]);
        _log.Events.ShouldContain(DiagnosticEvents.ComponentFailed);
    }

    [Fact]
    public async Task Tentar_de_novo_limpa_o_problema_anterior()
    {
        _downloads.Wrong.Add(ComponentId.Playnite);
        var service = NewService();
        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);
        _downloads.Wrong.Clear();

        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);

        Of(service, ComponentId.Playnite).ShouldBe(new ComponentState(ComponentId.Playnite, ComponentStanding.Ready, ApprovedComponents.Playnite.Version, JustArrived: true));
    }

    [Fact]
    public async Task Com_transmissao_no_ar_nada_e_baixado_nem_instalado()
    {
        _downloads.Here.Add(ComponentId.ViGEmBus);
        var service = NewService();
        _streamOn = true;

        await service.InstallAsync([ComponentId.Playnite, ComponentId.ViGEmBus], CancellationToken.None);

        Of(service, ComponentId.Playnite).ShouldBe(
            new ComponentState(ComponentId.Playnite, ComponentStanding.Missing, null, Problem: ComponentProblem.StreamOn));
        Of(service, ComponentId.ViGEmBus).ShouldBe(
            new ComponentState(ComponentId.ViGEmBus, ComponentStanding.Missing, null, ComponentStep.Downloaded, Problem: ComponentProblem.StreamOn));
        _downloads.Downloaded.ShouldBeEmpty();
        _forThePc.Runs.ShouldBeEmpty();
        _log.Events.ShouldNotContain(DiagnosticEvents.ComponentFailed);
    }

    [Fact]
    public async Task Transmissao_que_comeca_no_meio_para_o_download_e_nada_mais_e_baixado()
    {
        var service = NewService();
        _downloads.Hold = new TaskCompletionSource();
        Task installing = service.InstallAsync([ComponentId.Playnite, ComponentId.ViGEmBus], CancellationToken.None);
        Of(service, ComponentId.Playnite).Step.ShouldBe(ComponentStep.Downloading);

        _streamOn = true;
        _clock.Advance(AppUpdateService.StreamCheckInterval);
        await installing.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        service.All.Where(state => state.Id is ComponentId.Playnite or ComponentId.ViGEmBus)
            .ShouldAllBe(state => state.Problem == ComponentProblem.StreamOn && state.Step == ComponentStep.Idle);
        _downloads.Downloaded.ShouldBe([ComponentId.Playnite]);
        _log.Events.ShouldNotContain(DiagnosticEvents.ComponentFailed);
    }

    [Fact]
    public async Task Programa_aberto_e_visto_antes_de_baixar()
    {
        _installed[ComponentId.Playnite] = new InstalledComponent("10.67");
        _forThePerson.Open.Add(ComponentId.Playnite);
        var service = NewService();

        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);

        Of(service, ComponentId.Playnite).Problem.ShouldBe(ComponentProblem.ProgramOpen);
        _downloads.Downloaded.ShouldBeEmpty();
    }

    [Fact]
    public async Task Programa_que_abriu_durante_o_download_fica_para_depois()
    {
        _installed[ComponentId.Playnite] = new InstalledComponent("10.67");
        _downloads.OnDownload = _ => _forThePerson.Open.Add(ComponentId.Playnite);
        var service = NewService();

        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);

        Of(service, ComponentId.Playnite).ShouldBe(
            new ComponentState(ComponentId.Playnite, ComponentStanding.Old, "10.67", ComponentStep.Downloaded, Problem: ComponentProblem.ProgramOpen));
        _forThePerson.Runs.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ComponentInstallOutcome.Failed, ComponentProblem.NotInstalled)]
    [InlineData(ComponentInstallOutcome.Done, ComponentProblem.NotInstalled)]
    [InlineData(ComponentInstallOutcome.NotAllowed, ComponentProblem.NotAllowed)]
    [InlineData(ComponentInstallOutcome.OtherAccount, ComponentProblem.OtherAccount)]
    [InlineData(ComponentInstallOutcome.StreamOn, ComponentProblem.StreamOn)]
    [InlineData(ComponentInstallOutcome.InUse, ComponentProblem.ProgramOpen)]
    [InlineData(ComponentInstallOutcome.WrongFile, ComponentProblem.WrongFile)]
    [InlineData(ComponentInstallOutcome.Busy, ComponentProblem.WindowsBusy)]
    public async Task Quem_diz_se_instalou_e_o_PC_e_nao_o_instalador(ComponentInstallOutcome outcome, ComponentProblem expected)
    {
        _forThePc.DoNothing.Add(ComponentId.Sunshine);
        _forThePc.Result = new ComponentInstallResult(outcome, 7);
        var service = NewService();

        await service.InstallAsync([ComponentId.Sunshine], CancellationToken.None);

        Of(service, ComponentId.Sunshine).ShouldBe(
            new ComponentState(ComponentId.Sunshine, ComponentStanding.Missing, null, ComponentStep.Downloaded, Problem: expected),
            "the file stays, to try again without a new download");
        _log.Lines[^1].ShouldContain("code 7");
    }

    [Fact]
    public async Task Num_pedido_com_varios_cada_um_diz_como_foi()
    {
        _forThePc.DoNothing.Add(ComponentId.Sunshine);
        _forThePc.Results[ComponentId.Sunshine] = new ComponentInstallResult(ComponentInstallOutcome.Failed, 1);
        var service = NewService();

        await service.InstallAsync([ComponentId.Sunshine, ComponentId.ViGEmBus], CancellationToken.None);

        Of(service, ComponentId.Sunshine).Problem.ShouldBe(ComponentProblem.NotInstalled);
        Of(service, ComponentId.ViGEmBus).ShouldBe(new ComponentState(ComponentId.ViGEmBus, ComponentStanding.Ready, ApprovedComponents.ViGEmBus.Version, JustArrived: true));
    }

    [Fact]
    public async Task Instalado_mas_o_Windows_precisa_reiniciar()
    {
        _forThePc.Result = new ComponentInstallResult(ComponentInstallOutcome.RestartNeeded, 3010);
        var service = NewService();

        await service.InstallAsync([ComponentId.ViGEmBus], CancellationToken.None);

        Of(service, ComponentId.ViGEmBus).RestartNeeded.ShouldBeTrue();
    }

    [Fact]
    public async Task Instalador_que_quebra_nao_prende_o_componente_em_instalando()
    {
        _forThePerson.Throws = new InvalidOperationException("C:\\Users\\someone");
        var service = NewService();

        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);

        Of(service, ComponentId.Playnite).ShouldBe(
            new ComponentState(ComponentId.Playnite, ComponentStanding.Missing, null, ComponentStep.Downloaded, Problem: ComponentProblem.NotInstalled));
        _log.Lines.ShouldNotContain(line => line.Contains("someone", StringComparison.Ordinal));
        service.IsBusy.ShouldBeFalse();
    }

    [Fact]
    public async Task Dois_cliques_fazem_uma_coisa_so()
    {
        var service = NewService();
        _downloads.Hold = new TaskCompletionSource();
        Task first = service.InstallAsync([ComponentId.Playnite], CancellationToken.None);

        await service.InstallAsync([ComponentId.Playnite], CancellationToken.None);
        await service.DownloadAsync(ComponentId.ViGEmBus, CancellationToken.None);
        service.Look();
        Of(service, ComponentId.Playnite).Step.ShouldBe(ComponentStep.Downloading);
        _downloads.Hold.SetResult();
        await first;

        _downloads.Downloaded.ShouldBe([ComponentId.Playnite]);
        _forThePerson.Runs.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Fechar_o_app_no_meio_nao_vira_problema()
    {
        var service = NewService();
        _downloads.Hold = new TaskCompletionSource();
        using var closing = new CancellationTokenSource();
        Task installing = service.InstallAsync([ComponentId.Playnite], closing.Token);

        await closing.CancelAsync();
        await installing.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        _log.Events.ShouldNotContain(DiagnosticEvents.ComponentFailed);
        _forThePerson.Runs.ShouldBeEmpty();
        service.IsBusy.ShouldBeFalse();
    }

    private static ComponentState Of(ComponentService service, ComponentId id) => service.All.Single(state => state.Id == id);

    private ComponentService NewService()
    {
        var service = new ComponentService(_installed, _downloads, _forThePerson, _forThePc, () => _streamOn, _clock, _log);
        service.Changed += () => _seen.AddRange(service.All);
        service.Look();
        return service;
    }
}
