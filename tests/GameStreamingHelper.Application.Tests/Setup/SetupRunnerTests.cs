using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Setup;

/// <summary>E5f (ADR 0027, decision of E5): "Apply" does what was chosen, with one prompt at most, and says how each thing went.</summary>
public sealed class SetupRunnerTests
{
    private const string Programs = @"C:\Data\bin";

    private readonly FakeInstalled _installed = [];
    private readonly FakeDownloads _downloads = new();
    private readonly FakeSunshine _sunshine = new(Programs) { IsInstalled = false, HasViGEmBus = false };
    private readonly FakeInstaller _forThePerson;
    private readonly FakeInstaller _forThePc;
    private readonly FakePcSetup _together;
    private readonly TimerClock _time = new(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
    private readonly UpdateLog _log = new();
    private readonly ComponentService _components;
    private readonly SunshineSetupService _setup;
    private readonly SetupRunner _runner;
    private readonly List<string> _did = [];
    private readonly List<HealthItem> _found = [];
    private Dictionary<HealthFix, HealthAnswer> _answers = [];
    private Exception? _startupBreaks;
    private IReadOnlyList<SetupLine> _lines = [];
    private bool _streamOn;

    public SetupRunnerTests()
    {
        _forThePerson = new FakeInstaller(_installed);
        _forThePc = new FakeInstaller(_installed);
        _together = new FakePcSetup(_forThePc, _sunshine);
        var installer = new TogetherInstaller(_forThePc, _together);
        _components = new ComponentService(_installed, _downloads, _forThePerson, installer, () => _streamOn, _time, _log);
        _setup = new SunshineSetupService(_sunshine, Programs, () => true, () => _streamOn, _log);
        _runner = new SetupRunner(_components, installer, _setup, FixAsync, StartWithWindows, () => _streamOn, _time, _log);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Num_PC_limpo_faz_tudo_com_um_aviso_so()
    {
        await RunAsync();

        Told().ShouldBe(
        [
            "Install.Playnite Done",
            "Install.Sunshine Done Component.Row.JustArrived.Sunshine",
            "Install.ViGEmBus Done",
            "Install.Rtss Done",
            "Sunshine Done SunshineSetup.Answer.Applied",
            "Install.Extension Done",
            "SunshineLog Done",
            "StartWithWindows Done",
        ]);
        _forThePerson.Runs.ShouldHaveSingleItem().ShouldBe([ComponentId.Playnite]);
        var asked = _together.Asked.ShouldHaveSingleItem();
        asked.Programs.ShouldBe([ComponentId.Sunshine, ComponentId.ViGEmBus, ComponentId.Rtss]);
        asked.ShouldSatisfyAllConditions(one => one.IsNew.ShouldBeTrue(), one => one.Parts.ShouldBe(SunshineParts.App | SunshineParts.Controller | SunshineParts.Log));
        _sunshine.Files!.Apps!.ShouldContain("--playnite");
        _did.ShouldBe(["InstallExtension", "UseSunshineLog", "start with Windows"]);
        _setup.State!.ShouldSatisfyAllConditions(state => state.Answer.ShouldBe(SunshineAnswer.Applied), state => state.CanUndo.ShouldBeTrue());
    }

    [Fact]
    public async Task Sem_programa_a_instalar_o_Sunshine_e_ajustado_sozinho()
    {
        AllHere();
        _sunshine.Files = new SunshineFiles("fps = [30]\n", null);

        await RunAsync();

        Told().ShouldBe(["Sunshine Done SunshineSetup.Answer.Applied"]);
        _sunshine.Asked.ShouldBe(["apply Controller, Log"]);
        _together.Asked.ShouldBeEmpty();
    }

    /// <summary>Playnite needs no administrator: its installer does not take Sunshine along.</summary>
    [Fact]
    public async Task So_com_o_Playnite_a_instalar_o_aviso_e_o_do_Sunshine()
    {
        AllHere();
        _installed.Remove(ComponentId.Playnite);
        _sunshine.Files = new SunshineFiles("fps = [30]\n", null);

        await RunAsync();

        Told().ShouldBe(["Install.Playnite Done", "Sunshine Done SunshineSetup.Answer.Applied"]);
        _sunshine.Asked.ShouldBe(["apply Controller, Log"]);
        _together.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Quem_recusa_o_aviso_nao_recebe_outro()
    {
        AllHere();
        _installed.Remove(ComponentId.Rtss);
        _sunshine.Files = new SunshineFiles("fps = [30]\n", null);
        _together.IsRefused = true;

        await RunAsync();

        Told().ShouldBe(["Install.Rtss Failed Component.Row.NotAllowed", "Sunshine Failed SunshineSetup.Answer.NotAllowed"]);
        _together.Asked.Count.ShouldBe(1);
        _sunshine.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Sem_o_Sunshine_o_que_depende_dele_nao_e_tentado()
    {
        _downloads.Wrong.Add(ComponentId.Sunshine);

        await RunAsync();

        Told().ShouldBe(
        [
            "Install.Playnite Done",
            "Install.Sunshine Failed Component.Row.WrongFile",
            "Install.ViGEmBus Done",
            "Install.Rtss Done",
            "Sunshine Skipped Assistant.Skipped",
            "Install.Extension Done",
            "SunshineLog Skipped Assistant.Skipped",
            "StartWithWindows Done",
        ]);
        _together.Asked.ShouldBeEmpty();
        _forThePc.Runs.ShouldHaveSingleItem().ShouldBe([ComponentId.ViGEmBus, ComponentId.Rtss]);
    }

    [Fact]
    public async Task Com_o_site_do_RTSS_fora_do_ar_todo_o_resto_e_feito()
    {
        _downloads.SiteOut.Add(ComponentId.Rtss);

        await RunAsync();

        Told().ShouldBe(
        [
            "Install.Playnite Done",
            "Install.Sunshine Done Component.Row.JustArrived.Sunshine",
            "Install.ViGEmBus Done",
            "Install.Rtss Failed Component.Row.SiteOut.Rtss",
            "Sunshine Done SunshineSetup.Answer.Applied",
            "Install.Extension Done",
            "SunshineLog Done",
            "StartWithWindows Done",
        ]);
    }

    [Fact]
    public async Task Sunshine_que_o_instalador_nao_pos_no_PC_fica_sem_ajuste()
    {
        _forThePc.DoNothing.Add(ComponentId.Sunshine);

        await RunAsync();

        Told().ShouldContain("Install.Sunshine Failed Component.Row.NotInstalled");
        Told().ShouldContain("Sunshine Skipped Assistant.Skipped");
        _together.Asked.Count.ShouldBe(1);
        _sunshine.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Sem_o_Playnite_a_extensao_espera()
    {
        _forThePerson.Result = new ComponentInstallResult(ComponentInstallOutcome.Failed, 5);
        _forThePerson.DoNothing.Add(ComponentId.Playnite);

        await RunAsync();

        Told().ShouldContain("Install.Playnite Failed Component.Row.NotInstalled");
        Told().ShouldContain("Install.Extension Skipped Assistant.Skipped");
        _did.ShouldBe(["UseSunshineLog", "start with Windows"]);
        _together.Asked.ShouldHaveSingleItem().Parts.ShouldBe(SunshineParts.Controller | SunshineParts.Log, "nothing to open");
        _sunshine.Files!.Apps!.ShouldNotContain("Playnite");
    }

    // E22: the same with nothing else to install, when the change in Sunshine has a prompt of its own.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task O_aplicativo_do_Playnite_so_e_criado_com_o_Playnite_no_PC(bool installs)
    {
        AllHere();
        _installed.Remove(ComponentId.Playnite);
        _sunshine.HasPlaynite = false;
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, """{"apps":[]}""");
        if (!installs)
        {
            _downloads.Wrong.Add(ComponentId.Playnite);
        }

        await RunAsync();

        Told()[1].ShouldBe(installs ? "Sunshine Done SunshineSetup.Answer.Applied" : "Sunshine Skipped Assistant.Skipped");
        _sunshine.Asked.ShouldBe(installs ? ["apply App"] : []);
    }

    // Told to use a driver that is not there, Sunshine creates no controller at all.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sem_o_ViGEmBus_o_controle_do_Sunshine_fica_como_esta(bool withAnotherInstaller)
    {
        AllHere();
        _installed.Remove(ComponentId.ViGEmBus);
        _sunshine.HasViGEmBus = false;
        _sunshine.Files = new SunshineFiles("fps = [30]\n", null);
        _downloads.Wrong.Add(ComponentId.ViGEmBus);
        if (withAnotherInstaller)
        {
            _installed.Remove(ComponentId.Rtss);
        }

        await RunAsync();

        Told().ShouldContain("Install.ViGEmBus Failed Component.Row.WrongFile");
        Told().ShouldContain("Sunshine Done SunshineSetup.Answer.Applied");
        _sunshine.Files.Conf.ShouldBe("fps = [30]\nmin_log_level = 1\n");
        _sunshine.Asked.Count.ShouldBe(1);
    }

    [Fact]
    public async Task So_o_controle_escolhido_e_sem_o_ViGEmBus_nada_e_tentado_no_Sunshine()
    {
        AllHere();
        _installed.Remove(ComponentId.ViGEmBus);
        _sunshine.HasViGEmBus = false;
        _sunshine.Files = new SunshineFiles("fps = [30]\n", null);
        _downloads.Wrong.Add(ComponentId.ViGEmBus);

        await RunAsync(new SetupChoice(Parts: SunshineParts.Controller));

        Told().ShouldBe(["Install.ViGEmBus Failed Component.Row.WrongFile", "Sunshine Skipped Assistant.Skipped"]);
        _sunshine.Asked.ShouldBeEmpty();
    }

    // P1.
    [Fact]
    public async Task Transmissao_que_comeca_no_meio_para_tudo()
    {
        var (work, seen) = Propose();
        _streamOn = true;

        await RunAsync(work, seen);

        _lines.ShouldAllBe(line => line.IsOver);
        Told().ShouldContain("Install.Sunshine Failed Component.Row.StreamOn");
        Told().ShouldContain("StartWithWindows Failed Health.Answer.StreamOn");
        _downloads.Downloaded.ShouldBeEmpty();
        _forThePc.Runs.ShouldBeEmpty();
        _did.ShouldBeEmpty();
    }

    [Fact]
    public async Task O_que_da_errado_no_app_nao_para_o_resto()
    {
        _answers = new() { [HealthFix.InstallExtension] = HealthAnswer.PlayniteOpen };
        _startupBreaks = new UnauthorizedAccessException("C:\\Users\\Someone");

        await RunAsync();

        Told()[^3..].ShouldBe(
            ["Install.Extension Failed Health.Answer.PlayniteOpen", "SunshineLog Done", "StartWithWindows Failed Health.Answer.Failed"]);
        _log.Lines.ShouldContain("assistant: StartWithWindows failed: UnauthorizedAccessException");
    }

    [Fact]
    public async Task Cada_linha_acompanha_o_que_acontece()
    {
        List<string> seen = [];
        List<int> percents = [];
        _downloads.OnDownload = progress => progress(40);

        var (work, files) = Propose();
        _lines = SetupLine.For(work);
        SetupLine.PercentOf(_lines).ShouldBe(0);
        await _runner.RunAsync(
            work,
            files,
            change =>
            {
                _lines = [.. _lines.Select(change)];
                percents.Add(SetupLine.PercentOf(_lines));
                var line = _lines.Single(line => line.Task == "Install.Sunshine");
                seen.Add($"{line.Status} {line.Note} {line.Program!.Percent} | {_lines.Single(line => line.Task == SetupLine.Sunshine).Status}");
            },
            Token);

        seen.Distinct().ShouldBe(
        [
            "Waiting  0 | Waiting",
            "Working Component.Row.Downloading 0 | Waiting",
            "Working Component.Row.Downloading 40 | Waiting",
            "Waiting  40 | Waiting",
            "Working Component.Row.Installing 40 | Working",
            "Done Component.Row.JustArrived.Sunshine 0 | Working",
            "Done Component.Row.JustArrived.Sunshine 0 | Done",
        ]);
        percents.ShouldBeInOrder(SortDirection.Ascending, "it never goes back");
        percents[^1].ShouldBe(100);
    }

    [Fact]
    public async Task Espera_o_cartao_Programas_e_o_do_Sunshine()
    {
        AllHere();
        _installed.Remove(ComponentId.Playnite);
        _installed[ComponentId.Rtss] = new InstalledComponent("0.0.0.1");
        _sunshine.Files = new SunshineFiles("fps = [30]\n", null);
        var (work, seen) = Propose(new SetupChoice(Pieces: SetupPieces.All & ~SetupPieces.Rtss));
        _downloads.Hold = new TaskCompletionSource();
        var download = _components.DownloadAsync(ComponentId.Rtss, Token);
        _sunshine.Hold = new TaskCompletionSource();
        _setup.Look();
        var change = _setup.ApplyAsync(SunshineParts.Log, Token);

        var run = RunAsync(work, seen);
        _forThePerson.Runs.ShouldBeEmpty();
        _downloads.Hold.SetResult();
        await download;
        await EndAsync(() => _lines[0].IsOver && _lines[1].Status == SetupLineStatus.Working);
        _sunshine.Hold.SetResult();
        await change;
        await EndAsync(() => run.IsCompleted);

        // The card changed the files the person had seen here.
        Told().ShouldBe(["Install.Playnite Done", "Sunshine Failed SunshineSetup.Answer.Changed"]);

        async Task EndAsync(Func<bool> isOver)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(Token);
            limit.CancelAfter(TimeSpan.FromSeconds(30));
            while (!isOver())
            {
                _time.Advance(TimeSpan.FromMilliseconds(250));
                await Task.Delay(1, limit.Token);
            }
        }
    }

    [Fact]
    public async Task Fechar_o_app_no_meio_nao_conta_como_falha()
    {
        using var closing = new CancellationTokenSource();
        var (work, seen) = Propose(new SetupChoice(Settings: SetupSettings.StartWithWindows));
        _lines = SetupLine.For(work);
        await closing.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => _runner.RunAsync(work, seen, change => _lines = [.. _lines.Select(change)], closing.Token));

        Told().ShouldContain("StartWithWindows Waiting");
        _log.Lines.ShouldNotContain(line => line.Contains("failed", StringComparison.Ordinal));
    }

    private void AllHere()
    {
        foreach (var component in ApprovedComponents.All)
        {
            _installed[component.Id] = new InstalledComponent(component.Version);
        }

        _sunshine.IsInstalled = true;
        _sunshine.HasViGEmBus = true;
        _found.Add(new HealthItem(HealthSubject.Extension, HealthLevel.Ok, HealthFinding.ExtensionReady));
        _startsWithWindows = true;
    }

    private bool _startsWithWindows;

    /// <summary>What the assistant would propose for this PC, by the same rules.</summary>
    private (SetupWork Work, SunshineFiles? Seen) Propose(SetupChoice? choice = null)
    {
        _components.Look();
        bool IsMissing(ComponentId id) => _components.All.Single(state => state.Id == id).Standing == ComponentStanding.Missing;
        (var sunshine, var seen) = _setup.Foresee(IsMissing(ComponentId.Sunshine), IsMissing(ComponentId.ViGEmBus), IsMissing(ComponentId.Playnite));
        return (SetupPlan.For(_components.All, _found, sunshine, _startsWithWindows).Of(choice ?? new SetupChoice()), seen);
    }

    private Task RunAsync(SetupChoice? choice = null)
    {
        var (work, seen) = Propose(choice);
        return RunAsync(work, seen);
    }

    private Task RunAsync(SetupWork work, SunshineFiles? seen)
    {
        _lines = SetupLine.For(work);
        return _runner.RunAsync(work, seen, change => _lines = [.. _lines.Select(change)], Token);
    }

    private string[] Told() => [.. _lines.Select(line => $"{line.Task} {line.Status} {line.Note}".TrimEnd())];

    private Task<HealthAnswer> FixAsync(HealthFix fix, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var answer = _answers.GetValueOrDefault(fix);
        _did.Add(fix.ToString());
        return Task.FromResult(answer);
    }

    private void StartWithWindows()
    {
        if (_startupBreaks is not null)
        {
            throw _startupBreaks;
        }

        _did.Add("start with Windows");
    }
}
