using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Setup;

/// <summary>E5d (ADR 0027, decision of E5): the assistant reads the PC and goes from step to step without changing anything.</summary>
public sealed class SetupAssistantTests : IDisposable
{
    private readonly FakeInstalled _installed = [];
    private readonly FakeDownloads _downloads = new();
    private readonly FakeSunshine _sunshine = new(@"C:\Data\bin") { HasPlaynite = false };
    private readonly TimerClock _time = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly UpdateLog _log = new();
    private readonly HealthService _health;
    private readonly ComponentService _components;
    private readonly SunshineSetupService _setup;
    private readonly SetupAssistant _assistant;
    private readonly TaskCompletionSource<HealthAnswer> _fix = new();
    private readonly FakeEnvironmentModule _display = new("display", 2);
    private HealthItem _found = new(HealthSubject.Extension, HealthLevel.Ok, HealthFinding.ExtensionReady);
    private Resolution? _screen = new(2560, 1440);
    private bool _startsWithWindows;
    private bool _streamOn;

    public SetupAssistantTests()
    {
        _health = new HealthService(
            _ => Task.FromResult<IReadOnlyList<HealthItem>>([_found]),
            (_, _) => Task.FromResult(HealthAnswer.None),
            () => _streamOn,
            _time,
            _log);
        var forThePc = new FakeInstaller(_installed);
        var together = new TogetherInstaller(forThePc, new FakePcSetup(forThePc, _sunshine));
        _components = new ComponentService(_installed, _downloads, new FakeInstaller(_installed), together, () => _streamOn, _time, _log);
        _setup = new SunshineSetupService(_sunshine, @"C:\Data\bin", () => true, () => _streamOn, _log);
        var runner = new SetupRunner(
            _components, together, _setup, (_, _) => _fix.Task, () => _startsWithWindows = true, () => _streamOn, _time, _log);
        var trial = new ScreenTrial(
            new SessionOrchestrator([_display], new FakeSessionSnapshotStore(), new FakeBootIdentityProvider(), _time),
            (work, token) => work(token), () => _screen, () => [], () => _streamOn, _time, _log);
        _assistant = new SetupAssistant(_health, _components, _setup, () => _startsWithWindows, runner, trial, _time);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _health.Dispose();

    [Fact]
    public async Task Olhar_monta_a_proposta_e_nao_muda_nada()
    {
        _assistant.State.CanGoOn.ShouldBeFalse("nothing was read yet");
        List<bool> looking = [];
        _assistant.Changed += () => looking.Add(_assistant.State.IsLooking);

        await _assistant.LookAsync(Token);

        looking[0].ShouldBeTrue();
        _assistant.State.IsLooking.ShouldBeFalse();
        _assistant.State.Items.ShouldHaveSingleItem();
        _assistant.State.CanGoOn.ShouldBeTrue();
        _assistant.State.Work!.Settings.ShouldBe([SetupSettings.SunshineLog, SetupSettings.StartWithWindows]);
        _downloads.Downloaded.ShouldBeEmpty();
        _sunshine.Asked.ShouldBeEmpty();
        _setup.State.ShouldBeNull("the card shows what is there now, not what will be");
    }

    // On a clean PC the two programs are installed first, so what will change in Sunshine can already be said.
    [Fact]
    public async Task Sem_o_Sunshine_ja_diz_o_que_muda_nele_depois_de_instalado()
    {
        _sunshine.IsInstalled = false;
        _sunshine.HasViGEmBus = false;

        await _assistant.LookAsync(Token);

        _assistant.State.Plan!.Sunshine.Changes.Select(change => (change.Name, change.Before, change.After))
            .ShouldBe(
            [
                ("Playnite", null, """
                    "C:\Data\bin\GameStreamingHelper.LaunchWait.exe" --playnite
                    """),
                ("Playnite", null, """
                    "C:\Data\bin\GameStreamingHelper.Trigger.exe" start
                    """),
                ("gamepad", null, "x360"),
                ("gamepad_driver", null, "vigembus"),
                ("min_log_level", null, "1"),
            ]);
    }

    // The app does not install a driver over one it cannot read, so it does not count on it either.
    [Fact]
    public async Task So_conta_com_o_que_vai_instalar()
    {
        _installed[ComponentId.Sunshine] = new InstalledComponent(ApprovedComponents.Of(ComponentId.Sunshine).Version);
        _installed[ComponentId.ViGEmBus] = new InstalledComponent(null);
        _sunshine.Files = new SunshineFiles(string.Empty, null);
        _sunshine.HasViGEmBus = false;

        await _assistant.LookAsync(Token);

        _assistant.State.Plan!.Sunshine.Changes.ShouldHaveSingleItem().Name.ShouldBe("min_log_level");
    }

    // P1, P13.
    [Fact]
    public async Task Com_transmissao_nada_e_lido_e_ele_nao_avanca()
    {
        _streamOn = true;

        await _assistant.LookAsync(Token);

        _assistant.State.ShouldSatisfyAllConditions(
            state => state.IsWaiting.ShouldBeTrue(), state => state.Plan.ShouldBeNull(), state => state.CanGoOn.ShouldBeFalse());
        _components.All.ShouldBeEmpty();

        _streamOn = false;
        await _assistant.LookAsync(Token);
        _assistant.State.CanGoOn.ShouldBeTrue();
    }

    [Fact]
    public async Task Vai_e_volta_pelos_passos_e_guarda_a_escolha()
    {
        _assistant.GoOn();
        _assistant.State.Step.ShouldBe(SetupStep.Detect, "nothing was read yet");
        await _assistant.LookAsync(Token);
        _assistant.GoBack();
        _assistant.State.Step.ShouldBe(SetupStep.Detect);

        _assistant.GoOn();
        _assistant.Choose(choice => choice with { Pieces = choice.Pieces & ~SetupPieces.Rtss });
        _assistant.GoOn();
        _assistant.State.Step.ShouldBe(SetupStep.Propose);
        _assistant.Choose(choice => choice with { Settings = SetupSettings.None });
        _assistant.GoBack();
        _assistant.State.Step.ShouldBe(SetupStep.Components);

        _assistant.State.Work!.Pieces.ShouldNotContain(piece => piece.Id == SetupPieces.Rtss);
        _assistant.State.Work.Settings.ShouldBeEmpty();
    }

    [Fact]
    public async Task Aplica_o_que_foi_escolhido_e_mostra_ate_onde_foi()
    {
        await _assistant.ApplyAsync(Token);
        _assistant.State.Step.ShouldBe(SetupStep.Detect, "nothing was shown yet");
        await GoToProposeAsync();
        _assistant.State.CanApply.ShouldBeTrue();

        var apply = _assistant.ApplyAsync(Token);

        // Waits for the log of Sunshine, the first thing the app does by itself here.
        await UntilAsync(() => _assistant.State.Lines!.Any(line => line is { Task: "SunshineLog", Status: SetupLineStatus.Working }));
        _assistant.State.ShouldSatisfyAllConditions(
            state => state.Step.ShouldBe(SetupStep.Apply),
            state => state.IsApplying.ShouldBeTrue(),
            state => state.IsApplied.ShouldBeFalse(),
            state => state.CanGoBack.ShouldBeFalse(),
            state => state.CanGoOn.ShouldBeFalse());
        _assistant.CanUndoSunshine.ShouldBeFalse();
        var before = _assistant.State;
        await _assistant.LookAsync(Token);
        await _assistant.ApplyAsync(Token);
        await _assistant.UndoSunshineAsync(Token);
        _assistant.Begin();
        _assistant.State.ShouldBe(before, "the window that opens again shows the same work");

        _fix.SetResult(HealthAnswer.None);
        await apply;

        _assistant.State.ShouldSatisfyAllConditions(
            state => state.IsApplied.ShouldBeTrue(),
            state => state.HasLeft.ShouldBeFalse(),
            state => state.CanGoBack.ShouldBeFalse(),
            state => state.Lines!.ShouldAllBe(line => line.Status == SetupLineStatus.Done));
        _startsWithWindows.ShouldBeTrue();

        _assistant.Begin();
        _assistant.State.ShouldBe(new SetupState());
    }

    // P8: what changed meanwhile is shown before it is applied.
    [Fact]
    public async Task O_que_nao_deu_certo_volta_a_ser_proposto()
    {
        await GoToProposeAsync();
        _fix.SetResult(HealthAnswer.Failed);
        await _assistant.ApplyAsync(Token);
        _assistant.State.HasLeft.ShouldBeTrue();
        _assistant.State.CanGoBack.ShouldBeTrue();

        _assistant.GoBack();

        _assistant.State.ShouldSatisfyAllConditions(
            state => state.Step.ShouldBe(SetupStep.Propose), state => state.Plan.ShouldBeNull(), state => state.Lines.ShouldBeNull(), state => state.CanApply.ShouldBeFalse());
        await _assistant.LookAsync(Token);

        // The start with Windows was done.
        _assistant.State.Work!.Settings.ShouldBeEmpty();
        _assistant.State.Work.Sunshine.ShouldBeEmpty();
        _assistant.State.Work.Pieces.ShouldBeEmpty();
        _assistant.State.CanApply.ShouldBeFalse("there is nothing left the app can do");
    }

    [Theory]
    [InlineData(null, SetupLineStatus.Undone, "SunshineSetup.Answer.Undone")]
    [InlineData(SunshineSetupOutcome.NotAllowed, SetupLineStatus.Done, "SunshineSetup.Answer.NotAllowed")]
    public async Task Desfazer_so_mexe_no_Sunshine(SunshineSetupOutcome? outcome, SetupLineStatus status, string note)
    {
        await GoToProposeAsync();
        _fix.SetResult(HealthAnswer.None);
        await _assistant.ApplyAsync(Token);
        _assistant.CanUndoSunshine.ShouldBeTrue();
        _sunshine.Answer = outcome is { } answer ? new SunshineSetupResult(answer, null) : null;

        await _assistant.UndoSunshineAsync(Token);

        _assistant.State.IsApplied.ShouldBeTrue();
        var line = _assistant.State.Lines!.Single(line => line.Task == SetupLine.Sunshine);
        (line.Status, line.Note).ShouldBe((status, note));
        _assistant.CanUndoSunshine.ShouldBe(outcome is not null);
        _installed.Count.ShouldBe(ApprovedComponents.All.Count, "the programs stay");
    }

    // E5g.
    [Fact]
    public async Task Depois_de_aplicar_testa_a_tela_e_conclui()
    {
        await GoToProposeAsync();
        _assistant.State.Next.ShouldBe(SetupNext.Apply);
        _fix.SetResult(HealthAnswer.None);
        await _assistant.ApplyAsync(Token);
        (_assistant.State.Next, _assistant.State.CanDoNext).ShouldBe((SetupNext.GoOn, true));
        await _assistant.TryScreenAsync(Token);
        _display.Log.ShouldBeNull();
        _display.LastDesired.ShouldBeNull("the screen is only for the last step");

        _assistant.GoOn();
        (_assistant.State.Step, _assistant.State.Next, _assistant.State.CanDoNext).ShouldBe((SetupStep.Check, SetupNext.Finish, false));
        _assistant.State.TrialSize.ShouldBe(new Resolution(1280, 720));

        var trial = _assistant.TryScreenAsync(Token);
        var during = _assistant.State;
        during.ShouldSatisfyAllConditions(
            state => state.Trial.ShouldBe(SetupTrial.On),
            state => state.SecondsLeft.ShouldBe(ScreenTrial.Seconds),
            state => state.CanGoBack.ShouldBeFalse(),
            state => state.CanDoNext.ShouldBeFalse());
        await _assistant.TryScreenAsync(Token);
        await _assistant.FinishAsync(Token);
        await _assistant.LookAsync(Token);
        _assistant.Begin();
        _assistant.State.ShouldBe(during, "the window that opens again shows the same count");
        _time.Advance(TimeSpan.FromSeconds(4));
        _assistant.State.SecondsLeft.ShouldBe(6);
        await _assistant.StopTrialAsync();
        await trial;

        _assistant.State.Trial.ShouldBe(SetupTrial.Back);
        _assistant.SayNotSeen();
        (_assistant.State.Trial, _assistant.State.CanFinish).ShouldBe((SetupTrial.NotSeen, true));
        await _assistant.FinishAsync(Token);

        _assistant.State.ShouldSatisfyAllConditions(
            state => state.IsOver.ShouldBeTrue(),
            state => state.Left.ShouldBeEmpty(),
            state => state.IsSunshineNew.ShouldBeTrue(),
            state => state.CanGoBack.ShouldBeFalse(),
            state => (state.Next, state.CanDoNext).ShouldBe((SetupNext.Leave, true)));
        await _assistant.FinishAsync(Token);
        _assistant.Begin();
        _assistant.State.ShouldBe(new SetupState());
    }

    // E22d: the person may do what was left and come back.
    [Fact]
    public async Task A_conclusao_acompanha_o_PC_e_so_muda_quando_ha_o_que_mudar()
    {
        await _assistant.LookAgainAsync(Token);
        _assistant.State.ShouldBe(new SetupState(), "only the conclusion looks again");
        await GoToCheckAsync();
        _found = new HealthItem(HealthSubject.Playnite, HealthLevel.Attention, HealthFinding.PlayniteNotSetUp, HealthFix.OpenPlaynite);
        await _assistant.FinishAsync(Token);
        _assistant.State.Left.ShouldBe([_found]);
        var before = _assistant.State;

        await _assistant.LookAgainAsync(Token);
        _assistant.State.ShouldBeSameAs(before);

        _found = _found with { Level = HealthLevel.Ok, Finding = HealthFinding.PlayniteReady, Fix = HealthFix.None };
        await _assistant.LookAgainAsync(Token);
        _assistant.State.Left.ShouldBeEmpty();
    }

    // The PC of who already uses the app.
    [Fact]
    public async Task Sem_nada_para_aplicar_vai_direto_para_a_verificacao()
    {
        foreach (var program in ApprovedComponents.All)
        {
            _installed[program.Id] = new InstalledComponent(program.Version);
        }

        await GoToProposeAsync();
        _assistant.Choose(choice => choice with { Parts = SunshineParts.None, Settings = SetupSettings.None });

        (_assistant.State.Next, _assistant.State.CanDoNext).ShouldBe((SetupNext.GoOn, true));
        _assistant.GoOn();
        _assistant.State.Step.ShouldBe(SetupStep.Check);
        _assistant.GoBack();
        _assistant.State.Step.ShouldBe(SetupStep.Propose, "nothing was applied to go back to");
    }

    [Theory]
    [InlineData(null, false, SetupTrial.NoOtherSize)]
    [InlineData("driver", false, SetupTrial.Refused)]
    [InlineData(null, true, SetupTrial.StreamOn)]
    public async Task Teste_que_nao_da_para_fazer_nao_prende_ninguem(string? refused, bool stream, SetupTrial expected)
    {
        await GoToCheckAsync();
        _display.ApplyFails = refused;
        _screen = expected == SetupTrial.NoOtherSize ? null : _screen;
        _streamOn = stream;

        await _assistant.TryScreenAsync(Token);

        (_assistant.State.Trial, _assistant.State.CanFinish).ShouldBe((expected, true));
        _assistant.SayNotSeen();
        _assistant.State.Trial.ShouldBe(expected, "nobody was asked");
        _assistant.GoBack();
        (_assistant.State.Step, _assistant.State.Trial).ShouldBe((SetupStep.Apply, SetupTrial.Ready));
    }

    [Fact]
    public async Task A_tela_que_nao_volta_e_dita()
    {
        await GoToCheckAsync();
        _display.RevertFails = "driver";
        var trial = _assistant.TryScreenAsync(Token);
        await _assistant.StopTrialAsync();
        await trial;

        _assistant.State.Trial.ShouldBe(SetupTrial.NotBack);
    }

    // Skipping the trial is fine, and what is left is what the PC has now, not before "Apply".
    [Fact]
    public async Task A_conclusao_diz_o_que_ainda_falta()
    {
        await GoToCheckAsync();
        _found = new HealthItem(HealthSubject.SunshineApps, HealthLevel.Attention, HealthFinding.AppsMissing);

        await _assistant.FinishAsync(Token);

        _assistant.State.Left.ShouldHaveSingleItem().Finding.ShouldBe(HealthFinding.AppsMissing);
        _assistant.State.IsOver.ShouldBeTrue();
    }

    private async Task GoToCheckAsync()
    {
        await GoToProposeAsync();
        _fix.SetResult(HealthAnswer.None);
        await _assistant.ApplyAsync(Token);
        _assistant.GoOn();
        _assistant.State.Step.ShouldBe(SetupStep.Check);
    }

    private async Task GoToProposeAsync()
    {
        _sunshine.IsInstalled = false;
        _sunshine.HasViGEmBus = false;
        await _assistant.LookAsync(Token);
        _assistant.GoOn();
        _assistant.GoOn();
        _assistant.GoOn();
        _assistant.State.Step.ShouldBe(SetupStep.Propose, "only \"Apply\" goes further");
    }

    private static async Task UntilAsync(Func<bool> happened)
    {
        while (!happened())
        {
            await Task.Delay(1, Token);
        }
    }

    [Fact]
    public async Task Espera_o_cartao_Programas_terminar()
    {
        _downloads.Hold = new TaskCompletionSource();
        _components.Look();
        var download = _components.DownloadAsync(ComponentId.Rtss, Token);

        var look = _assistant.LookAsync(Token);
        look.IsCompleted.ShouldBeFalse();
        await _assistant.LookAsync(Token); // asked again meanwhile: nothing

        _downloads.Hold.SetResult();
        await download;
        while (!look.IsCompleted)
        {
            _time.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Yield();
        }

        _assistant.State.Plan.ShouldNotBeNull();
    }
}
