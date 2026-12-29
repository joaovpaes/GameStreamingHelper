using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Components;

/// <summary>E21d: the app tells once that a program has a newer approved version, only with no stream on (ADR 0028, section 3).</summary>
public sealed class ComponentWatchTests
{
    private readonly FakeInstalled _installed = [];
    private readonly FakeDownloads _downloads = new();
    private readonly TimerClock _clock = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly UpdateLog _log = new();
    private readonly SwitchOn _switch = new();
    private readonly List<ComponentId[]> _told = [];
    private readonly ComponentService _service;
    private readonly ComponentWatch _watch;
    private bool _streamOn;

    public ComponentWatchTests()
    {
        _installed[ComponentId.Sunshine] = new InstalledComponent("2026.906.222525");
        _installed[ComponentId.Rtss] = new InstalledComponent(ApprovedComponents.Rtss.Version);
        var installer = new FakeInstaller(_installed);
        _service = new ComponentService(_installed, _downloads, installer, installer, () => _streamOn, _clock, _log);
        _watch = new ComponentWatch(_service, _switch, () => _streamOn, _clock, _log);
        _watch.Waiting += programs => _told.Add([.. programs]);
    }

    [Fact]
    public void Avisa_uma_vez_so_do_que_da_para_atualizar_e_nao_baixa()
    {
        _watch.Round().ShouldBeTrue();
        _watch.Round().ShouldBeTrue();

        _told.ShouldHaveSingleItem().ShouldBe([ComponentId.Sunshine], "what is missing or ready is no news");
        _downloads.Downloaded.ShouldBeEmpty();
        _log.Lines.ShouldBe(["a newer version is approved: Sunshine 2026.906.222525"]);
    }

    [Fact]
    public void Tudo_em_dia_nao_avisa()
    {
        _installed.Remove(ComponentId.Sunshine);

        _watch.Round().ShouldBeTrue();

        _told.ShouldBeEmpty();
        _log.Lines.ShouldBeEmpty();
    }

    [Fact]
    public void Quem_ja_viu_na_tela_nao_recebe_aviso()
    {
        _watch.Seen();

        _watch.Round().ShouldBeTrue();

        _told.ShouldBeEmpty();
    }

    [Fact]
    public async Task Com_transmissao_ou_desligado_espera_e_nem_olha_o_PC()
    {
        _streamOn = true;
        _watch.Round().ShouldBeFalse();
        (_streamOn, _switch.On) = (false, false);
        _watch.Round().ShouldBeFalse();
        _service.All.ShouldBeEmpty();

        _switch.On = true;
        _downloads.Hold = new TaskCompletionSource();
        _service.Look();
        var download = _service.DownloadAsync(ComponentId.Playnite, CancellationToken.None);
        _watch.Round().ShouldBeFalse("the person is already dealing with it");
        _downloads.Hold.SetResult();
        await download;

        _watch.Round().ShouldBeTrue();
        _told.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_primeira_volta_vem_3_minutos_depois_de_abrir_e_a_ultima_e_a_do_aviso()
    {
        _streamOn = true;
        var running = _watch.RunAsync(CancellationToken.None);
        _clock.Advance(ComponentWatch.FirstRound);
        _told.ShouldBeEmpty();

        _streamOn = false;
        for (int i = 0; i < 100 && !running.IsCompleted; i++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            _clock.Advance(ComponentWatch.RoundInterval);
        }

        await running;
        _told.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Fechar_o_app_encerra_a_espera()
    {
        using var closing = new CancellationTokenSource();
        var running = _watch.RunAsync(closing.Token);

        await closing.CancelAsync();
        await running;

        _told.ShouldBeEmpty();
    }

    private sealed class SwitchOn : IFeatureFlags
    {
        public bool On { get; set; } = true;

        public bool IsEnabled(string key) => key == FeatureCatalog.ComponentsKey && On;
    }
}
