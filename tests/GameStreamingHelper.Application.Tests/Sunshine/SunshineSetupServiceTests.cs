using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Application.Tests.Updates;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Sunshine;

/// <summary>E52c (ADR 0027): what the card of Sunshine shows, and what it asks for.</summary>
public sealed class SunshineSetupServiceTests
{
    private const string Programs = @"C:\Data\bin";
    private const string ScreenOn = FakeSunshine.RestIsReady + "dd_configuration_option = ensure_active\n";
    private const string WithPlaynite = """{"apps":[{"name":"Playnite","cmd":"Playnite.FullscreenApp.exe"}]}""";
    private const string OnlyDesktop = """{"apps":[{"name":"Desktop","cmd":""}]}""";

    private readonly FakeSunshine _sunshine = new(Programs) { Files = new SunshineFiles(ScreenOn, WithPlaynite) };
    private readonly UpdateLog _log = new();
    private bool _programsThere = true;
    private bool _streamOn;
    private bool _offersRescue;

    [Fact]
    public void Olhar_mostra_o_que_mudaria_e_nao_pede_nada()
    {
        var service = NewService();
        service.State.ShouldBeNull("before the first look");

        service.Look();

        var state = service.State!;
        state.Standing.ShouldBe(SunshineStanding.ToChange);
        state.Note.ShouldBe(SunshineNote.None);
        state.Changes.Select(SunshineSetup.PartOf).ShouldBe([SunshineParts.Screen, SunshineParts.Commands]);
        state.Of(SunshineParts.Commands).ShouldHaveSingleItem().Name.ShouldBe("Playnite");
        state.CanUndo.ShouldBeFalse();
        state.Answer.ShouldBeNull();
        _sunshine.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Aplicar_muda_o_que_foi_mostrado_e_desfazer_devolve()
    {
        var before = _sunshine.Files;
        var service = Looked();

        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        var state = service.State!;
        state.Standing.ShouldBe(SunshineStanding.Ready);
        state.CanUndo.ShouldBeTrue();
        state.Answer.ShouldBe(SunshineAnswer.Applied);

        await service.UndoAsync(CancellationToken.None);

        service.State!.Answer.ShouldBe(SunshineAnswer.Undone);
        service.State.CanUndo.ShouldBeFalse();
        _sunshine.Files!.Conf.ShouldBe(before!.Conf);
        _sunshine.Asked.ShouldBe(["apply Screen, Commands", "undo"]);
        _log.Events.ShouldBe([DiagnosticEvents.SunshineSetUp, DiagnosticEvents.SunshineSetUp]);
    }

    [Fact]
    public async Task So_pede_a_parte_escolhida_e_que_tem_o_que_mudar()
    {
        var service = Looked();
        await service.ApplyAsync(SunshineParts.None, CancellationToken.None);
        _sunshine.Asked.ShouldBeEmpty("nothing was chosen");

        await service.ApplyAsync(SunshineParts.Screen, CancellationToken.None);
        service.State!.Changes.Select(SunshineSetup.PartOf).ShouldBe([SunshineParts.Commands], "the rest waits for the person");
        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        _sunshine.Asked.ShouldBe(["apply Screen", "apply Commands"]);
    }

    [Fact]
    public async Task O_ajuste_de_video_so_aparece_quando_o_Sunshine_usa_uma_placa_AMD()
    {
        Looked().State!.Of(SunshineParts.Video).ShouldBeEmpty();

        _sunshine.UsesAmd = true;
        var service = Looked();
        service.State!.Of(SunshineParts.Video).Select(change => change.Name).ShouldBe(["amd_max_au_size", "av1_mode"]);
        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        _sunshine.Asked.ShouldBe(["apply Screen, Commands, Video"]);
        service.State.Standing.ShouldBe(SunshineStanding.Ready);
    }

    // Without the driver, "vigembus" would leave the stream with no controller at all.
    [Fact]
    public async Task O_controle_so_e_mudado_com_o_ViGEmBus_no_PC()
    {
        _sunshine.Files = new SunshineFiles("min_log_level = 1\n", WithPlaynite);
        _sunshine.HasViGEmBus = false;
        var service = Looked();
        service.State!.Of(SunshineParts.Controller).ShouldBeEmpty();
        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);
        service.State.Standing.ShouldBe(SunshineStanding.Ready);
        service.State.Note.ShouldBe(SunshineNote.NoViGEmBus);

        _sunshine.HasViGEmBus = true;
        service.Look();
        service.State.Standing.ShouldBe(SunshineStanding.ToChange);
        service.State.Note.ShouldBe(SunshineNote.None);
        service.State.Of(SunshineParts.Controller).Select(change => change.Name).ShouldBe(["gamepad", "gamepad_driver"]);
    }

    [Fact]
    public void Registro_sem_o_que_o_app_le_e_algo_a_mudar()
    {
        _sunshine.Files = new SunshineFiles("gamepad = x360\ngamepad_driver = vigembus\nmin_log_level = 2\n", """{"apps":[{"name":"P","prep-cmd":[{"do":"C:\\Data\\bin\\GameStreamingHelper.Trigger.exe start","undo":""}]}]}""");

        var state = Looked().State!;

        state.Standing.ShouldBe(SunshineStanding.ToChange);
        state.Changes.ShouldHaveSingleItem().Name.ShouldBe("min_log_level");
    }

    // A recommendation is not something the app lacks.
    [Fact]
    public async Task So_com_a_recomendacao_por_aplicar_o_Sunshine_ja_trabalha_com_o_app()
    {
        _sunshine.UsesAmd = true;
        var service = Looked();
        service.State!.Standing.ShouldBe(SunshineStanding.ToChange);

        await service.ApplyAsync(SunshineParts.Screen | SunshineParts.Commands, CancellationToken.None);
        service.State.Standing.ShouldBe(SunshineStanding.Suggestion);
        service.State.Changes.Count.ShouldBe(2);

        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, null);
        service.Look();
        service.State.Standing.ShouldBe(SunshineStanding.NoPlaynite, "what is lacking comes first");
        service.State.Changes.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Nada_a_desfazer_nao_pede_nada()
    {
        await Looked().UndoAsync(CancellationToken.None);

        _sunshine.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Com_transmissao_nem_chega_a_pedir()
    {
        _streamOn = true;
        var service = Looked();

        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        service.State!.Answer.ShouldBe(SunshineAnswer.StreamOn);
        service.State.Standing.ShouldBe(SunshineStanding.ToChange);
        _sunshine.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Configuracao_mudada_depois_de_mostrada_e_mostrada_de_novo()
    {
        var service = Looked();
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady + "fps = [30]\n", WithPlaynite);

        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        service.State!.Answer.ShouldBe(SunshineAnswer.Changed);
        service.State.Changes.ShouldHaveSingleItem().Kind.ShouldBe(SunshineChangeKind.Preparation);
        _log.Events.ShouldBe([DiagnosticEvents.SunshineSetupFailed]);
    }

    [Fact]
    public async Task Olhar_de_novo_apaga_a_resposta_anterior()
    {
        var service = Looked();
        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        service.Look();

        service.State!.Answer.ShouldBeNull();
    }

    [Theory]
    [InlineData(SunshineSetupOutcome.Done, SunshineAnswer.Applied)]
    [InlineData(SunshineSetupOutcome.DoneInPart, SunshineAnswer.UndoneInPart)]
    [InlineData(SunshineSetupOutcome.NotAllowed, SunshineAnswer.NotAllowed)]
    [InlineData(SunshineSetupOutcome.OtherAccount, SunshineAnswer.OtherAccount)]
    [InlineData(SunshineSetupOutcome.NoSunshine, SunshineAnswer.NoSunshine)]
    [InlineData(SunshineSetupOutcome.Changed, SunshineAnswer.Changed)]
    [InlineData(SunshineSetupOutcome.StreamOn, SunshineAnswer.StreamOn)]
    [InlineData(SunshineSetupOutcome.NotUnderstood, SunshineAnswer.NotUnderstood)]
    [InlineData(SunshineSetupOutcome.ProgramMissing, SunshineAnswer.ProgramMissing)]
    [InlineData(SunshineSetupOutcome.LeftInPart, SunshineAnswer.LeftInPart)]
    [InlineData(SunshineSetupOutcome.SunshineClosed, SunshineAnswer.SunshineClosed)]
    [InlineData(SunshineSetupOutcome.Failed, SunshineAnswer.Failed)]
    public async Task Cada_fim_tem_a_sua_resposta(SunshineSetupOutcome outcome, SunshineAnswer expected)
    {
        _sunshine.Answer = new SunshineSetupResult(outcome, 7);
        var service = Looked();

        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        service.State!.Answer.ShouldBe(expected);
        _log.Lines.ShouldBe([$"Sunshine: {expected} (code 7)"]);
    }

    [Fact]
    public async Task Um_erro_inesperado_vira_resposta_e_deixa_tentar_de_novo()
    {
        _sunshine.Breaks = new InvalidOperationException(@"C:\Users\someone");
        var service = Looked();

        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        service.State!.Answer.ShouldBe(SunshineAnswer.Failed);
        service.IsBusy.ShouldBeFalse();
        _log.Lines.ShouldHaveSingleItem().ShouldNotContain("Users");
    }

    [Fact]
    public async Task Fechar_o_app_no_meio_nao_e_erro()
    {
        using var closing = new CancellationTokenSource();
        _sunshine.Breaks = new OperationCanceledException();
        var service = Looked();
        await closing.CancelAsync();

        await service.ApplyAsync(SunshineParts.All, closing.Token);

        _log.Lines.ShouldBeEmpty();
        service.IsBusy.ShouldBeFalse();
    }

    [Fact]
    public async Task Uma_coisa_de_cada_vez()
    {
        _sunshine.Hold = new TaskCompletionSource();
        var service = Looked();
        int changed = 0;
        service.Changed += () => changed++;

        var first = service.ApplyAsync(SunshineParts.All, CancellationToken.None);
        service.IsBusy.ShouldBeTrue();
        service.IsChanging.ShouldBeTrue();
        changed.ShouldBe(1, "the screen shows that it began");
        await service.UndoAsync(CancellationToken.None);
        service.Look();
        _sunshine.Hold.SetResult();
        await first;

        service.IsBusy.ShouldBeFalse();
        changed.ShouldBe(2);
        _sunshine.Asked.ShouldBe(["apply Screen, Commands"]);
    }

    [Fact]
    public void Sem_Sunshine_ou_sem_conseguir_ler_nao_ha_o_que_mudar()
    {
        _sunshine.IsInstalled = false;
        Looked().State.ShouldBe(new SunshineSetupState(SunshineStanding.Missing, []), new SameState());

        _sunshine.IsInstalled = true;
        _sunshine.Files = null;
        Looked().State!.Standing.ShouldBe(SunshineStanding.NotUnderstood);

        _sunshine.Files = new SunshineFiles(ScreenOn, "{");
        Looked().State!.Standing.ShouldBe(SunshineStanding.NotUnderstood);
    }

    // Sunshine opens no stream when a command does not run (P3), so they are only shown when they can.
    [Fact]
    public async Task Sem_os_programas_na_pasta_fixa_os_comandos_esperam()
    {
        _programsThere = false;
        var service = Looked();

        service.State!.Note.ShouldBe(SunshineNote.ProgramsNotThere);
        service.State.Changes.ShouldHaveSingleItem().Kind.ShouldBe(SunshineChangeKind.Option);
        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);
        _sunshine.Asked.ShouldBe(["apply Screen"]);
        service.State.Standing.ShouldBe(SunshineStanding.Ready);
        service.State.Note.ShouldBe(SunshineNote.ProgramsNotThere, "it is not all set yet");

        _programsThere = true;
        service.Look();
        service.State.Changes.ShouldHaveSingleItem().Kind.ShouldBe(SunshineChangeKind.Preparation);
    }

    [Fact]
    public void Pasta_que_o_Sunshine_nao_abre_deixa_os_comandos_de_fora()
    {
        var service = new SunshineSetupService(_sunshine, @"C:\Users\a$b\bin", () => true, () => false, _log);

        service.Look();

        service.State!.Note.ShouldBe(SunshineNote.FolderName);
        service.State.Changes.ShouldHaveSingleItem().Kind.ShouldBe(SunshineChangeKind.Option);
    }

    [Fact]
    public void Diz_quando_o_Sunshine_guarda_os_aplicativos_em_outro_arquivo()
    {
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady + "file_apps = D:/x.json\n", null);

        Looked().State!.ShouldSatisfyAllConditions(
            state => state.Note.ShouldBe(SunshineNote.AppsElsewhere), state => state.Standing.ShouldBe(SunshineStanding.Ready));
    }

    [Fact]
    public async Task Sem_um_aplicativo_que_abre_o_Playnite_o_app_cria_um()
    {
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, OnlyDesktop);
        var service = Looked();
        service.State!.ShouldSatisfyAllConditions(
            state => state.Standing.ShouldBe(SunshineStanding.ToChange),
            state => state.Note.ShouldBe(SunshineNote.None),
            state => state.OpensPlaynite.ShouldBeFalse("not yet"),
            state => state.Of(SunshineParts.App).Count.ShouldBe(2),
            state => state.Of(SunshineParts.Commands).ShouldBeEmpty("they come with it"));

        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        _sunshine.Asked.ShouldBe(["apply App"]);
        service.State!.Standing.ShouldBe(SunshineStanding.Ready);
        service.State.OpensPlaynite.ShouldBeTrue();
    }

    [Fact]
    public void Aplicativo_novo_tambem_espera_os_programas_na_pasta_fixa()
    {
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, OnlyDesktop);
        _programsThere = false;

        Looked().State!.ShouldSatisfyAllConditions(
            state => state.Note.ShouldBe(SunshineNote.ProgramsNotThere), state => state.Changes.ShouldBeEmpty());
    }

    // "All set" would be wrong: without it no device profile is ever applied.
    [Fact]
    public void Quando_o_app_nao_pode_criar_o_aplicativo_diz_o_que_falta()
    {
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, OnlyDesktop);
        _sunshine.HasPlaynite = false;
        _sunshine.HasViGEmBus = false;
        Looked().State!.ShouldSatisfyAllConditions(
            state => state.Standing.ShouldBe(SunshineStanding.NoPlaynite), state => state.Note.ShouldBe(SunshineNote.NoPlaynite));

        _sunshine.HasPlaynite = true;
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, """{"apps":[{"name":"Playnite","cmd":"outro.exe"}]}""");
        Looked().State!.ShouldSatisfyAllConditions(
            state => state.Standing.ShouldBe(SunshineStanding.NoPlaynite), state => state.Note.ShouldBe(SunshineNote.NameTaken));

        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, null);
        Looked().State!.Standing.ShouldBe(SunshineStanding.NoPlaynite);

        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady + """global_prep_cmd = [{"do":"C:\\Data\\bin\\GameStreamingHelper.Trigger.exe start","undo":""}]""", null);
        Looked().State!.Standing.ShouldBe(SunshineStanding.Ready);
    }

    // E5f: the assistant shows the changes by itself, and may ask while the card looks at the files.
    [Fact]
    public async Task O_assistente_aplica_os_arquivos_que_ele_mostrou()
    {
        var service = NewService();
        (var state, var seen) = service.Foresee(withSunshine: false, withViGEmBus: false, withPlaynite: false);
        state.Changes.Count.ShouldBe(2);
        seen.ShouldBe(_sunshine.Files);

        (await service.ApplyAsync(seen!, SunshineParts.Screen, CancellationToken.None)).ShouldBe(SunshineAnswer.Applied);

        service.State!.ShouldSatisfyAllConditions(now => now.CanUndo.ShouldBeTrue(), now => now.Answer.ShouldBe(SunshineAnswer.Applied));
        (await service.ApplyAsync(seen!, SunshineParts.Commands, CancellationToken.None)).ShouldBe(SunshineAnswer.Changed, "they are not those anymore");
        _streamOn = true;
        (await service.ApplyAsync(_sunshine.Files!, SunshineParts.Commands, CancellationToken.None)).ShouldBe(SunshineAnswer.StreamOn);
        _sunshine.Asked.Count.ShouldBe(2);
        service.IsBusy.ShouldBeFalse();
    }

    [Fact]
    public async Task Com_o_cartao_ocupado_o_assistente_sabe_que_nada_foi_pedido()
    {
        var service = Looked();
        _sunshine.Hold = new TaskCompletionSource();
        var card = service.ApplyAsync(SunshineParts.All, CancellationToken.None);

        (await service.ApplyAsync(_sunshine.Files!, SunshineParts.All, CancellationToken.None)).ShouldBeNull();
        service.Answered(new SunshineSetupResult(SunshineSetupOutcome.StreamOn, 63)).ShouldBe(SunshineAnswer.StreamOn);

        _sunshine.Hold.SetResult();
        await card;
        service.State!.Answer.ShouldBe(SunshineAnswer.Applied);
        _sunshine.Asked.Count.ShouldBe(1);
    }

    [Fact]
    public void A_mudanca_que_foi_com_a_instalacao_aparece_no_cartao()
    {
        var service = NewService();

        service.Answered(new SunshineSetupResult(SunshineSetupOutcome.NotAllowed, null)).ShouldBe(SunshineAnswer.NotAllowed);

        service.State!.Answer.ShouldBe(SunshineAnswer.NotAllowed);
        _log.Events.ShouldBe([DiagnosticEvents.SunshineSetupFailed]);
    }

    [Fact]
    public void De_um_Sunshine_por_instalar_nao_ha_arquivos_vistos()
    {
        _sunshine.IsInstalled = false;

        NewService().Foresee(withSunshine: true, withViGEmBus: true, withPlaynite: true).Seen.ShouldBeNull();
        NewService().Foresee(withSunshine: false, withViGEmBus: true, withPlaynite: true).ShouldSatisfyAllConditions(
            now => now.Seen.ShouldBeNull(), now => now.State.Standing.ShouldBe(SunshineStanding.Missing));
    }

    // E22: the application that opens Playnite is only foreseen with a Playnite to open, here or on its way.
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void O_aplicativo_do_Playnite_conta_com_o_que_vai_ser_instalado(bool isHere, bool isComing, bool expected)
    {
        _sunshine.HasPlaynite = isHere;
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, OnlyDesktop);
        Foreseen(isNew: false).ShouldBe(expected);

        _sunshine.IsInstalled = false;
        Foreseen(isNew: true).ShouldBe(expected);

        bool Foreseen(bool isNew) => NewService().Foresee(withSunshine: isNew, withViGEmBus: true, withPlaynite: isComing).State
            .Changes.Any(change => change is { Kind: SunshineChangeKind.Application, Name: "Playnite" });
    }

    // E13e: only with the switch on, and never as something that is lacking.
    [Fact]
    public async Task O_aplicativo_do_resgate_so_e_oferecido_com_o_interruptor_ligado()
    {
        var service = Looked();
        service.State!.Of(SunshineParts.Rescue).ShouldBeEmpty();
        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);
        service.State.Standing.ShouldBe(SunshineStanding.Ready);

        _offersRescue = true;
        service.Look();
        service.State.Standing.ShouldBe(SunshineStanding.Suggestion);
        service.State.Changes.ShouldAllBe(change => change.Name == SunshineSetup.RescueApp);

        _programsThere = false;
        service.Look();
        service.State.Changes.ShouldBeEmpty("it would open a program that is not there");
        _programsThere = true;
        service.Look();

        await service.ApplyAsync(SunshineParts.All, CancellationToken.None);
        service.State.Standing.ShouldBe(SunshineStanding.Ready);
        service.State.CanUndo.ShouldBeTrue();
        _sunshine.Files!.Apps!.ShouldContain(SunshineSetup.RescueApp);
    }

    private SunshineSetupService NewService() =>
        new(_sunshine, Programs, () => _programsThere, () => _streamOn, _log, () => _offersRescue);

    private SunshineSetupService Looked()
    {
        var service = NewService();
        service.Look();
        return service;
    }

    /// <summary>Lists are compared by what is in them.</summary>
    private sealed class SameState : IEqualityComparer<SunshineSetupState?>
    {
        public bool Equals(SunshineSetupState? x, SunshineSetupState? y) =>
            x is not null && y is not null && x.Changes.SequenceEqual(y.Changes) && x with { Changes = y.Changes } == y;

        public int GetHashCode(SunshineSetupState? obj) => 0;
    }
}
