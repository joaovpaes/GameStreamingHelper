using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Programs;
using GameStreamingHelper.Application.Tests.Channel;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Programs;

/// <summary>When the app puts the Trigger and the gate in the fixed folder, and when it keeps its hands off (ADR 0028, section 2).</summary>
public class FixedProgramsServiceTests
{
    private const string Trigger = "GameStreamingHelper.Trigger.exe";
    private const string Gate = "GameStreamingHelper.LaunchWait.exe";

    private readonly FakePrograms _programs = new();
    private readonly FakeCurrentSettingsProvider _settings = new(AppSettings.CreateDefault());
    private readonly ListLog _log = new();
    private bool _streamOn;

    public FixedProgramsServiceTests() => Switch(on: true);

    [Fact]
    public async Task Desligado_nao_cria_nem_olha_nada()
    {
        Switch(on: false);

        await NewService().CheckAsync(CancellationToken.None);

        _programs.Looks.ShouldBe(0);
        _programs.InPlace.ShouldBeEmpty();
        _log.Lines.ShouldBeEmpty();
    }

    [Fact]
    public async Task Ligado_poe_os_dois_programas_e_depois_nao_olha_mais()
    {
        var service = NewService();

        await service.CheckAsync(CancellationToken.None);
        int looks = _programs.Looks;
        await service.CheckAsync(CancellationToken.None);

        _programs.InPlace.ShouldBe(_programs.Bundled);
        _programs.LastPut.ShouldBe(_programs.Bundled);
        _programs.Looks.ShouldBe(looks);
        _log.Events.ShouldBe([DiagnosticEvents.FixedProgramPut, DiagnosticEvents.FixedProgramPut]);
    }

    // The card of Sunshine points the commands to this folder (E52).
    [Fact]
    public async Task O_cartao_do_Sunshine_tambem_mantem_a_pasta_e_e_avisado_quando_eles_chegam()
    {
        Switch(on: false);
        _settings.Current = _settings.Current with { Features = _settings.Current.Features.With(FeatureCatalog.SunshineSetupKey, true) };
        var service = NewService();
        List<bool> there = [];
        service.Arrived += () => there.Add(service.AreThere);
        service.AreThere.ShouldBeFalse();

        await service.CheckAsync(CancellationToken.None);

        there.ShouldBe([false, true], "one, then both");
        service.CommandsFolder.ShouldBe(service.FixedFolder);
    }

    [Fact]
    public async Task Versao_nova_troca_so_o_que_mudou()
    {
        _programs.InPlace[Trigger] = "trigger 1";
        _programs.InPlace[Gate] = "gate 0";

        await NewService().CheckAsync(CancellationToken.None);

        _programs.Puts.ShouldBe([Gate]);
    }

    [Fact]
    public async Task Com_transmissao_no_ar_espera_ela_acabar()
    {
        _streamOn = true;
        var service = NewService();

        await service.CheckAsync(CancellationToken.None);
        _programs.InPlace.ShouldBeEmpty();
        _streamOn = false;
        await service.CheckAsync(CancellationToken.None);

        _programs.InPlace.ShouldBe(_programs.Bundled);
    }

    [Fact]
    public async Task Transmissao_que_comeca_entre_os_dois_deixa_o_segundo_para_depois()
    {
        _programs.OnPut = () => _streamOn = true;
        var service = NewService();

        await service.CheckAsync(CancellationToken.None);
        _programs.Puts.ShouldBe([Trigger]);
        _streamOn = false;
        await service.CheckAsync(CancellationToken.None);

        _programs.InPlace.ShouldBe(_programs.Bundled);
    }

    [Fact]
    public async Task Programa_em_uso_fica_para_a_proxima_volta_e_o_outro_entra()
    {
        _programs.Answers[Trigger] = FixedProgramPut.Busy;
        var service = NewService();

        await service.CheckAsync(CancellationToken.None);
        _programs.InPlace.Keys.ShouldBe([Gate]);
        _programs.Answers.Clear();
        await service.CheckAsync(CancellationToken.None);

        _programs.InPlace.ShouldBe(_programs.Bundled, ignoreOrder: true);
    }

    [Fact]
    public async Task Depois_de_cinco_voltas_com_falha_desiste_com_um_aviso_so()
    {
        _programs.Answers[Trigger] = FixedProgramPut.Busy;
        var service = NewService();

        for (int round = 0; round < 8; round++)
        {
            await service.CheckAsync(CancellationToken.None);
        }

        _programs.Puts.Count(file => file == Trigger).ShouldBe(FixedProgramsService.MaxFailedRounds);
        _log.Events.Count(e => e == DiagnosticEvents.FixedProgramFailed).ShouldBe(1);
    }

    [Fact]
    public async Task O_log_diz_a_falha_de_cada_programa()
    {
        _programs.Answers[Trigger] = FixedProgramPut.Busy;
        _programs.Answers[Gate] = FixedProgramPut.Refused;

        await NewService().CheckAsync(CancellationToken.None);

        _log.Lines.ShouldBe(
        [
            Trigger + " did not go to the fixed folder: in use; tried again in the next rounds",
            Gate + " did not go to the fixed folder: refused by the antivirus; not tried again",
        ]);
    }

    [Fact]
    public async Task Arquivo_que_nao_da_para_ler_conta_como_falha_e_nao_como_sumido()
    {
        _programs.Unreadable = Trigger;
        var service = NewService();

        await service.CheckAsync(CancellationToken.None);
        _programs.Puts.ShouldBe([Gate]);
        _programs.Unreadable = null;
        await service.CheckAsync(CancellationToken.None);

        _programs.Puts.ShouldBe([Gate, Trigger]);
    }

    // Decision A of 2026-12-28: the app does not fight the antivirus (ADR 0061, section 3).
    [Fact]
    public async Task O_que_o_antivirus_tirou_nao_volta_sozinho_e_o_log_diz_uma_vez()
    {
        await NewService().CheckAsync(CancellationToken.None);
        _programs.InPlace.Remove(Trigger);
        _programs.Puts.Clear();
        var afterRestart = NewService();

        await afterRestart.CheckAsync(CancellationToken.None);
        await afterRestart.CheckAsync(CancellationToken.None);

        _programs.Puts.ShouldBeEmpty();
        _log.Events.Count(e => e == DiagnosticEvents.FixedProgramGone).ShouldBe(1);
    }

    [Fact]
    public async Task O_que_ja_estava_certo_tambem_fica_anotado_para_nao_voltar_sozinho()
    {
        // The app closed between putting the file and writing it down.
        _programs.InPlace[Trigger] = "trigger 1";
        _programs.InPlace[Gate] = "gate 1";

        await NewService().CheckAsync(CancellationToken.None);

        _programs.LastPut.ShouldBe(_programs.Bundled);
        _programs.Puts.ShouldBeEmpty();
    }

    [Fact]
    public async Task Recusa_do_antivirus_nao_e_tentada_de_novo()
    {
        _programs.Answers[Trigger] = FixedProgramPut.Refused;
        var service = NewService();

        await service.CheckAsync(CancellationToken.None);
        await service.CheckAsync(CancellationToken.None);

        _programs.Puts.ShouldBe([Trigger, Gate]);
        _log.Events.Count(e => e == DiagnosticEvents.FixedProgramFailed).ShouldBe(1);
    }

    [Fact]
    public async Task Desligar_e_ligar_de_novo_tenta_outra_vez()
    {
        _programs.Answers[Trigger] = FixedProgramPut.Refused;
        var service = NewService();
        await service.CheckAsync(CancellationToken.None);

        Switch(on: false);
        await service.CheckAsync(CancellationToken.None);
        Switch(on: true);
        _programs.Answers.Clear();
        await service.CheckAsync(CancellationToken.None);

        _programs.InPlace.ShouldBe(_programs.Bundled, ignoreOrder: true);
    }

    [Fact]
    public async Task O_log_nao_traz_pasta_nenhuma()
    {
        _programs.Answers[Trigger] = FixedProgramPut.Busy;
        await NewService().CheckAsync(CancellationToken.None);

        _log.Lines.ShouldNotBeEmpty();
        _log.Lines.ShouldAllBe(line => !line.Contains('\\') && !line.Contains('/'));
    }

    [Fact]
    public async Task A_pasta_dos_comandos_so_e_a_fixa_com_os_dois_programas_la_e_o_recurso_ligado()
    {
        var service = NewService();
        service.CommandsFolder.ShouldBe(FakePrograms.App);

        await service.CheckAsync(CancellationToken.None);
        service.CommandsFolder.ShouldBe(FakePrograms.Fixed);

        _programs.InPlace.Remove(Gate);
        service.CommandsFolder.ShouldBe(FakePrograms.App);

        _programs.InPlace[Gate] = "gate 1";
        Switch(on: false);
        service.CommandsFolder.ShouldBe(FakePrograms.App);
    }

    // Decision of 2026-12-29 (E4b): next to the installed app an update would end the stream, and an uninstall would leave Sunshine
    // without its Trigger.
    [Fact]
    public async Task No_app_instalado_a_pasta_fixa_vale_mesmo_com_o_recurso_desligado()
    {
        Switch(on: false);
        var service = NewService(installed: true);

        await service.CheckAsync(CancellationToken.None);

        _programs.InPlace.ShouldBe(_programs.Bundled);
        service.CommandsFolder.ShouldBe(FakePrograms.Fixed);
    }

    [Fact]
    public async Task O_laco_olha_ao_abrir_e_segue_depois_de_um_erro()
    {
        var bothPut = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _programs.Broken = true;
        _programs.OnPut = () =>
        {
            if (_programs.Puts.Count == 2)
            {
                bothPut.SetResult();
            }
        };
        using var stopping = new CancellationTokenSource();

        // The first round runs before the first wait, so the error is already in the log.
        Task loop = NewService().RunAsync(TimeSpan.FromMilliseconds(20), stopping.Token);
        _log.Events[0].ShouldBe(DiagnosticEvents.FixedProgramFailed);
        _programs.Broken = false;

        await bothPut.Task.WaitAsync(TimeSpan.FromSeconds(30), CancellationToken.None);
        await stopping.CancelAsync();
        await loop;
    }

    private FixedProgramsService NewService(bool installed = false) =>
        new(_programs, new FeatureFlags(_settings), () => _streamOn, TimeProvider.System, _log, installed);

    /// <summary>The card of Sunshine keeps the folder too, and the assistant keeps the card: both are off here.</summary>
    private void Switch(bool on) =>
        _settings.Current = _settings.Current with
        {
            Features = new FeatureSettings()
                .With(FeatureCatalog.SetupAssistantKey, false)
                .With(FeatureCatalog.SunshineSetupKey, false)
                .With(FeatureCatalog.FixedProgramFolderKey, on),
        };

    private sealed class FakePrograms : IFixedPrograms
    {
        public const string App = @"C:\App";
        public const string Fixed = @"C:\Data\bin";

        public Dictionary<string, string> Bundled { get; } = new() { [Trigger] = "trigger 1", [Gate] = "gate 1" };

        public Dictionary<string, string> InPlace { get; } = [];

        public Dictionary<string, string> LastPut { get; } = [];

        public Dictionary<string, FixedProgramPut> Answers { get; } = [];

        public List<string> Puts { get; } = [];

        public int Looks { get; private set; }

        public string? Unreadable { get; set; }

        public bool Broken { get; set; }

        public Action? OnPut { get; set; }

        public string AppFolder => App;

        public string FixedFolder => Fixed;

        public bool IsThere(string file) => InPlace.ContainsKey(file);

        public FixedProgramLook Look(string file)
        {
            Looks++;
            if (Broken)
            {
                throw new InvalidOperationException("unexpected");
            }

            return file == Unreadable
                ? throw new IOException("in use")
                : new FixedProgramLook(Bundled.GetValueOrDefault(file), InPlace.GetValueOrDefault(file), LastPut.GetValueOrDefault(file));
        }

        public Task<FixedProgramPut> PutAsync(string file, string hash, CancellationToken cancellationToken)
        {
            Puts.Add(file);
            OnPut?.Invoke();
            var answer = Answers.GetValueOrDefault(file, FixedProgramPut.Done);
            if (answer == FixedProgramPut.Done)
            {
                InPlace[file] = hash;
            }

            return Task.FromResult(answer);
        }

        public void WriteDown(string file, string hash) => LastPut[file] = hash;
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
