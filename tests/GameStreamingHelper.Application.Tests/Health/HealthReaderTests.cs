using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Health;

/// <summary>E5b: what is asked of the PC, and what happens when the PC does not answer.</summary>
public sealed class HealthReaderTests
{
    private const string Log = @"C:\Sunshine\config\sunshine.log";

    private readonly FakeInstalled _programs = new()
    {
        [ComponentId.Sunshine] = new InstalledComponent(ApprovedComponents.Sunshine.Version),
        [ComponentId.ViGEmBus] = new InstalledComponent(ApprovedComponents.ViGEmBus.Version),
        [ComponentId.Playnite] = new InstalledComponent(ApprovedComponents.Playnite.Version),
        [ComponentId.Rtss] = new InstalledComponent(ApprovedComponents.Rtss.Version),
    };

    private readonly FakePc _pc = new();
    private readonly UpdateLog _log = new();
    private AppSettings? _settings = AppSettings.CreateDefault() with { SunshineLogPath = Log };
    private Func<SunshineSetupState?> _sunshine = () => new SunshineSetupState(SunshineStanding.Ready, [], OpensPlaynite: true);
    private Func<bool> _isTriggerGone = () => false;

    [Fact]
    public async Task Junta_o_que_cada_um_diz()
    {
        var items = await ReadAsync();

        items.Where(item => item.Level != HealthLevel.Ok).Select(item => item.Finding).ShouldBe([HealthFinding.HdrOff]);
        items.Single(item => item.Subject == HealthSubject.Video).Detail.ShouldBe("Card");
        _log.Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task O_registro_configurado_que_sumiu_pode_ser_trocado_pelo_que_o_Sunshine_grava()
    {
        _settings = _settings! with { SunshineLogPath = @"D:\old\sunshine.log" };

        var item = (await ReadAsync()).Single(item => item.Subject == HealthSubject.SunshineLog);

        item.Finding.ShouldBe(HealthFinding.LogGone);
        item.Fix.ShouldBe(HealthFix.UseSunshineLog);
    }

    [Fact]
    public async Task O_RTSS_so_e_exigido_quando_algum_perfil_limita_os_quadros()
    {
        _pc.RtssNow = new RtssFacts(IsRunning: false, CanStart: true, CanWrite: true);
        (await ReadAsync()).Single(item => item.Subject == HealthSubject.Rtss).Level.ShouldBe(HealthLevel.Ok);

        _settings = _settings! with { Profiles = [Limiting(ProfileValueMode.Leave), Limiting(ProfileValueMode.FollowClient)] };

        (await ReadAsync()).Single(item => item.Subject == HealthSubject.Rtss).Fix.ShouldBe(HealthFix.StartRtss);
    }

    [Fact]
    public async Task O_Sunshine_fechado_ou_sem_o_Trigger_aparece()
    {
        _pc.Running = [new ProcessFacts("explorer", 1, false, true)];
        _isTriggerGone = () => true;

        var items = await ReadAsync();

        items.Where(item => item.Level == HealthLevel.Attention).Select(item => item.Finding).ShouldBe([HealthFinding.SunshineClosed, HealthFinding.TriggerGone]);
    }

    // The PC of the person can be in any state.
    [Fact]
    public async Task Uma_leitura_que_falha_nao_cala_as_outras()
    {
        _pc.Breaks = true;
        _sunshine = () => throw new InvalidOperationException(@"C:\Users\someone");
        _isTriggerGone = () => throw new IOException("x");

        var items = await ReadAsync();

        items.ShouldNotContain(item => item.Level == HealthLevel.Attention && item.Subject != HealthSubject.SunshineLog);
        items.Single(item => item.Subject == HealthSubject.Playnite).Level.ShouldBe(HealthLevel.Ok);
        _log.Lines.Count.ShouldBeGreaterThan(8);
        _log.Lines.ShouldAllBe(line => !line.Contains("Users", StringComparison.Ordinal));
        _log.Events.Distinct().ShouldBe([DiagnosticEvents.HealthNotRead]);
    }

    [Fact]
    public async Task Sem_as_configuracoes_do_app_ainda_ha_o_que_dizer()
    {
        _settings = null;

        (await ReadAsync()).Single(item => item.Subject == HealthSubject.SunshineLog).Finding.ShouldBe(HealthFinding.LogNotSet);
    }

    [Fact]
    public async Task Fechar_o_app_no_meio_para_a_leitura()
    {
        using var closing = new CancellationTokenSource();
        await closing.CancelAsync();
        _pc.Breaks = true;

        await Should.ThrowAsync<OperationCanceledException>(() => NewReader().ReadAsync(closing.Token));
    }

    [Fact]
    public async Task O_pacote_de_diagnostico_leva_o_resultado()
    {
        var result = await new HealthSource(NewReader()).CollectAsync(new DiagnosticWindow(DateTime.MinValue, DateTime.MaxValue), TestContext.Current.CancellationToken);

        result.HasLog.ShouldBeFalse();
        result.Environment.ShouldBe(["health: 11 of 12 ok · HdrOff (Info)"]);
    }

    private static ClientProfile Limiting(ProfileValueMode mode) => new()
    {
        Id = "p",
        Name = "P",
        Display = new DisplayProfileSettings
        {
            Resolution = new ProfileValue<Resolution> { Mode = ProfileValueMode.Leave },
            Hdr = new ProfileValue<bool> { Mode = ProfileValueMode.Leave },
            FpsLimit = new ProfileValue<int> { Mode = mode },
        },
    };

    private Task<IReadOnlyList<HealthItem>> ReadAsync() => NewReader().ReadAsync(TestContext.Current.CancellationToken);

    private HealthReader NewReader() => new(_programs, _pc, _pc, () => _settings, () => _sunshine(), () => _isTriggerGone(), _log);

    private sealed class FakePc : ISystemFactsReader, IHealthProbe
    {
        public bool Breaks { get; set; }

        public RtssFacts RtssNow { get; set; } = new(IsRunning: true, CanStart: false, CanWrite: true);

        public IReadOnlyList<ProcessFacts> Running { get; set; } = [new ProcessFacts("Sunshine", 7, true, false)];

        public IReadOnlyList<MonitorFacts>? Monitors() => Answer<IReadOnlyList<MonitorFacts>>([new MonitorFacts("Screen", true, 1920, 1080, 60, true, false)]);

        public IReadOnlyList<GpuFacts>? Gpus() => Answer<IReadOnlyList<GpuFacts>>([new GpuFacts("Card", null, null)]);

        public DriverFacts? VirtualGamepadDriver() => null;

        public IReadOnlyList<ProcessFacts>? Processes(IReadOnlyCollection<string> names) => Answer(Running);

        public string? FindSunshineLog() => Answer(Log);

        public bool FileExists(string path) => Answer(path == Log);

        public IReadOnlyList<string> SampleLog(string path) => Answer<IReadOnlyList<string>>(["[x]: Info: Found H.264 encoder: h264_amf [amdvce]"]);

        public bool HasOldViGEmBusUpdater() => Answer(false);

        public RtssFacts Rtss() => Answer(RtssNow);

        public PlayniteOwnFacts Playnite(string? folder) => Answer(new PlayniteOwnFacts(IsSetUp: true, TakesController: null));

        public PlayniteExtensionState Extension(string? folder) => Answer(PlayniteExtensionState.Installed);

        public Task<ElevatedCloseSetupState> AdministratorAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Answer(ElevatedCloseSetupState.Allowed));
        }

        public int WindowsBuild() => Answer(HealthRule.TestedWindowsBuild);

        private T Answer<T>(T answer) => Breaks ? throw new UnauthorizedAccessException(@"C:\Users\someone") : answer;
    }
}
