using System.Text.Json;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Domain.Monitoring;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Sunshine;

/// <summary>E52a: the least that changes in Sunshine, and how it is taken back (ADR 0027, decision of E52).</summary>
public sealed class SunshineSetupTests
{
    private const string Folder = @"C:\Users\José\AppData\Local\GameStreamingHelper\bin";
    private const string Trigger = "\"" + Folder + @"\GameStreamingHelper.Trigger.exe""";
    private const string Gate = "\"" + Folder + @"\GameStreamingHelper.LaunchWait.exe""";
    private const string Playnite = @"""C:\Users\José\AppData\Local\Playnite\Playnite.FullscreenApp.exe""";
    private const string OldFolder = @"C:\Apps\Game Streaming Helper";

    /// <summary>What every PC gets; the video of an AMD card has tests of its own.</summary>
    private const SunshineParts Both = SunshineParts.Screen | SunshineParts.Commands;

    /// <summary>As Sunshine writes it: four spaces, names in order.</summary>
    private const string AppsAsWritten =
        """
        {
            "apps": [
                {
                    "auto-detach": true,
                    "cmd": "",
                    "image-path": "desktop.png",
                    "name": "Desktop",
                    "prep-cmd": []
                },
                {
                    "cmd": "\"C:\\Users\\José\\AppData\\Local\\Playnite\\Playnite.FullscreenApp.exe\"",
                    "elevated": false,
                    "name": "Playnite",
                    "prep-cmd": [
                        {
                            "do": "cmd /c echo oi",
                            "elevated": true,
                            "undo": ""
                        }
                    ],
                    "wait-all": true
                }
            ],
            "env": {
                "PATH": "$(PATH);$(ProgramFiles(x86))\\Steam"
            }
        }
        """;

    // Everything as in a PC already set up: the auxiliary would have nothing to do.
    [Fact]
    public void Tudo_certo_nao_muda_nada()
    {
        const string conf = "amd_max_au_size = 6400000\ngamepad = x360\nmin_log_level = 1\n";
        string apps = Apps(App("Playnite", Gate + " " + Playnite, Prep(Trigger + " start", Trigger + " end")));

        var plan = SunshineSetup.Plan(conf, apps, Folder, Both)!;

        plan.Changes.ShouldBeEmpty();
        plan.Conf.ShouldBe(conf);
        plan.Apps.ShouldBe(apps);
    }

    [Fact]
    public void O_app_que_abre_o_Playnite_ganha_os_comandos_e_o_resto_do_arquivo_fica_igual()
    {
        var plan = SunshineSetup.Plan(string.Empty, AppsAsWritten, Folder, Both)!;

        plan.Changes.ShouldHaveSingleItem().ShouldBe(
            new SunshineChange(SunshineChangeKind.Preparation, "Playnite", null, Trigger + " start", null, Trigger + " end"));
        // What was there comes first, as the guide says for a command that opens the app.
        string added = $$""", {"do": {{Quoted(Trigger + " start")}}, "elevated": false, "undo": {{Quoted(Trigger + " end")}}}""";
        plan.Apps.ShouldBe(AppsAsWritten.ReplaceLineEndings("\n").Replace("}\n            ],", "}" + added + "\n            ],", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Playnite, true)]
    [InlineData(@"C:\Playnite\playnite.fullscreenapp.exe --hidesplashscreen", true)]
    [InlineData(@"""C:\Playnite\Playnite.DesktopApp.exe"" --startfullscreen", true)]
    [InlineData(Gate + " " + Playnite, true)]
    // João, 2026-12-22: only where Playnite is opened in full screen.
    [InlineData(@"C:\Playnite\Playnite.DesktopApp.exe", false)]
    [InlineData("playnite://playnite/start/1f0b", false)]
    [InlineData(@"C:\Steam\steam.exe -bigpicture", false)]
    [InlineData("", false)]
    public void So_o_app_que_abre_o_Playnite_em_tela_cheia_ganha_os_comandos(string command, bool expected) =>
        SunshineSetup.Plan(string.Empty, Apps(App("X", command)), Folder, Both)!.Changes.Any(change => change.IsNew).ShouldBe(expected);

    [Fact]
    public void O_Playnite_aberto_pelos_comandos_soltos_tambem_conta()
    {
        string apps = JsonSerializer.Serialize(new { apps = new[] { new Dictionary<string, object> { ["name"] = "X", ["detached"] = new[] { Playnite } } } });

        var plan = SunshineSetup.Plan(string.Empty, apps, Folder, Both)!;

        plan.Changes.ShouldHaveSingleItem().IsNew.ShouldBeTrue();
        Preparations(plan.Apps!, "X").ShouldBe([(Trigger + " start", Trigger + " end", false)]);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    [InlineData("[]")]
    [InlineData("[ ]")]
    public void Lista_vazia_de_qualquer_jeito_recebe_os_comandos(string empty)
    {
        string apps = $$"""{"apps":[{"name":"P","prep-cmd":{{empty}},"cmd":"Playnite.FullscreenApp.exe"}],"env":{} }""";

        var plan = SunshineSetup.Plan(string.Empty, apps, Folder, Both)!;

        Preparations(plan.Apps!, "P").ShouldBe([(Trigger + " start", Trigger + " end", false)]);
    }

    [Theory]
    [InlineData(OldFolder + @"\GameStreamingHelper.Trigger.exe", OldFolder + @"\GameStreamingHelper.LaunchWait.exe")]
    [InlineData(OldFolder + @"\SunshineHelper.Trigger.exe", OldFolder + @"\SunshineHelper.LaunchWait.exe")]
    public void Comandos_de_outra_pasta_ou_do_nome_antigo_passam_para_a_pasta_fixa(string oldTrigger, string oldGate)
    {
        string gate = $"\"{oldGate}\" {Playnite} --hidesplashscreen";
        string apps = Apps(App("Playnite", gate, Prep($"\"{oldTrigger}\" start", $"\"{oldTrigger}\" end")));

        var plan = SunshineSetup.Plan(string.Empty, apps, Folder, Both)!;

        plan.Changes.ShouldBe(
        [
            new SunshineChange(
                SunshineChangeKind.Preparation, "Playnite", $"\"{oldTrigger}\" start", Trigger + " start", $"\"{oldTrigger}\" end", Trigger + " end"),
            new SunshineChange(SunshineChangeKind.Command, "Playnite", gate, $"{Gate} {Playnite} --hidesplashscreen"),
        ]);
        Preparations(plan.Apps!, "Playnite").ShouldBe([(Trigger + " start", Trigger + " end", false)]);
    }

    // The same file written another way: not a change to show to anyone.
    [Theory]
    [InlineData(Folder + @"\GameStreamingHelper.Trigger.exe start")]
    [InlineData("\"C:/Users/José/AppData/Local/GameStreamingHelper/bin/GameStreamingHelper.Trigger.exe\" start")]
    [InlineData(@"""c:\users\josé\appdata\local\gamestreaminghelper\bin\gamestreaminghelper.trigger.exe"" start")]
    public void O_mesmo_programa_escrito_de_outro_jeito_fica_como_esta(string command) =>
        SunshineSetup.Plan(string.Empty, Apps(App("P", Playnite, Prep(command, Trigger + " end"))), Folder, Both)!.Changes.ShouldBeEmpty();

    [Fact]
    public void O_Trigger_deixa_de_rodar_como_administrador()
    {
        string apps = Apps(App("P", Playnite, Prep(Trigger + " start", Trigger + " end", "true")));

        var plan = SunshineSetup.Plan(string.Empty, apps, Folder, Both)!;

        plan.Changes.ShouldHaveSingleItem().WasElevated.ShouldBeTrue();
        Preparations(plan.Apps!, "P").ShouldBe([(Trigger + " start", Trigger + " end", false)]);
    }

    // The folder can be written by any program of the person: as administrator, nothing is pointed there.
    [Theory]
    [InlineData(@"cmd /c net stop algo && C:\Apps\GameStreamingHelper.Trigger.exe start")]
    [InlineData(@"C:\Apps\GameStreamingHelper.Trigger.exe start agora")]
    [InlineData(@"C:\tools\wait.exe ..\x\GameStreamingHelper.Trigger.exe start")]
    public void Comando_de_administrador_com_outra_coisa_junto_fica_como_esta(string command)
    {
        string apps = Apps(App("P", Playnite, Prep(command, string.Empty, "true")));

        SunshineSetup.Plan(string.Empty, apps, Folder, Both)!.Apps.ShouldBe(apps);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("\"true\"")]
    [InlineData("1")]
    public void Nada_que_rode_como_administrador_aponta_para_a_pasta_da_pessoa(string elevated)
    {
        string apps = $$"""{"apps":[{"name":"P","elevated":{{elevated}},"cmd":"C:\\A\\GameStreamingHelper.LaunchWait.exe x","prep-cmd":[{"do":"C:\\A\\GameStreamingHelper.Trigger.exe start","undo":"","elevated":{{elevated}}}]}],"env":{} }""";

        var plan = SunshineSetup.Plan(string.Empty, apps, Folder, Both)!;

        plan.Changes.ShouldHaveSingleItem().Kind.ShouldBe(SunshineChangeKind.Preparation);
        Preparations(plan.Apps!, "P").ShouldBe([(Trigger + " start", "", false)]);
        plan.Apps!.ShouldContain(@"C:\\A\\GameStreamingHelper.LaunchWait.exe x");
    }

    [Fact]
    public void Outro_programa_na_mesma_linha_continua_nela()
    {
        const string both = @"cmd /c C:\Apps\GameStreamingHelper.Trigger.exe start & echo fim";
        string apps = Apps(App("P", Playnite, Prep(both, string.Empty)));

        SunshineSetup.Plan(string.Empty, apps, Folder, Both)!.Changes.ShouldHaveSingleItem().After
            .ShouldBe($"cmd /c {Trigger} start & echo fim");
    }

    [Fact]
    public void Os_comandos_de_todos_os_apps_mudam_de_pasta_e_nao_sao_repetidos_no_app()
    {
        string conf = "a = 1\nglobal_prep_cmd = " + Preps(Prep("nircmd.exe x", "nircmd.exe y", "true"), Prep(@"C:\A\GameStreamingHelper.Trigger.exe start", @"C:\A\GameStreamingHelper.Trigger.exe end")) + "\nb = 2\n";

        var plan = SunshineSetup.Plan(conf, Apps(App("Playnite", Playnite)), Folder, Both)!;

        plan.Changes.ShouldHaveSingleItem().Name.ShouldBeNull();
        plan.Conf.ShouldBe("a = 1\nglobal_prep_cmd = " + Preps(Prep("nircmd.exe x", "nircmd.exe y", "true"), Prep(Trigger + " start", Trigger + " end")) + "\nb = 2\n");
    }

    [Fact]
    public void O_app_que_nao_usa_os_comandos_de_todos_ganha_os_dele()
    {
        string conf = "global_prep_cmd = " + Preps(Prep(Trigger + " start", Trigger + " end"));
        string apps = $$"""{"apps":[{"name":"P","exclude-global-prep-cmd":"true","cmd":"Playnite.FullscreenApp.exe"}],"env":{} }""";

        SunshineSetup.Plan(conf, apps, Folder, Both)!.Changes.ShouldHaveSingleItem().IsNew.ShouldBeTrue();
    }

    [Theory]
    [InlineData("verify_only")]
    [InlineData("ensure_active")]
    [InlineData("ensure_primary")]
    [InlineData("ensure_only_display")]
    public void O_Sunshine_deixa_de_mexer_na_tela(string value)
    {
        string conf = $"dd_resolution_option = manual\r\ndd_configuration_option = {value}\r\nencoder = amdvce\r\n";

        var plan = SunshineSetup.Plan(conf, null, Folder, Both)!;

        plan.Changes.ShouldHaveSingleItem().ShouldBe(new SunshineChange(SunshineChangeKind.Option, "dd_configuration_option", value, "disabled"));
        plan.Conf.ShouldBe("dd_resolution_option = manual\r\ndd_configuration_option = disabled\r\nencoder = amdvce\r\n");
        plan.Apps.ShouldBeNull();
    }

    [Fact]
    public void Comentario_na_linha_da_tela_fica_nela()
    {
        const string conf = "dd_configuration_option = ensure_active   # minha tela\n";

        var plan = SunshineSetup.Plan(conf, null, Folder, Both)!;

        plan.Changes.ShouldHaveSingleItem().Before.ShouldBe("ensure_active");
        plan.Conf.ShouldBe("dd_configuration_option = disabled   # minha tela\n");
        SunshineSetup.Undo(plan.Conf, null, plan.Changes, _ => false)!.Conf.ShouldBe(conf);
    }

    // Without it, or with a word Sunshine does not know, the others do nothing.
    [Theory]
    [InlineData("dd_resolution_option = manual\ndd_hdr_option = auto")]
    [InlineData("dd_configuration_option = disabled")]
    [InlineData("dd_configuration_option = outra")]
    [InlineData("dd_configuration_option = disabled\ndd_configuration_option = ensure_active")]
    public void Tela_ja_desligada_no_Sunshine_nao_muda_nada(string conf) =>
        SunshineSetup.Plan(conf, null, Folder, Both)!.Changes.ShouldBeEmpty();

    [Fact]
    public void Cada_parte_so_muda_o_que_e_dela()
    {
        const string conf = "dd_configuration_option = ensure_active\n";
        string apps = Apps(App("Playnite", Playnite));

        SunshineSetup.Plan(conf, apps, Folder, SunshineParts.Screen)!.Changes.ShouldHaveSingleItem().Kind.ShouldBe(SunshineChangeKind.Option);
        SunshineSetup.Plan(conf, apps, Folder, SunshineParts.Commands)!.Changes.ShouldHaveSingleItem().Kind.ShouldBe(SunshineChangeKind.Preparation);
        SunshineSetup.Plan(conf, apps, Folder, SunshineParts.Video)!.Changes.ShouldAllBe(change => SunshineSetup.PartOf(change) == SunshineParts.Video);
        SunshineSetup.Plan(conf, apps, Folder, SunshineParts.None)!.Changes.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"apps":{}}""")]
    [InlineData("""{"apps":[{"name":"P","name":"Q","cmd":"Playnite.FullscreenApp.exe"}]}""")]
    [InlineData("""{"apps":[{"name":"P"},]}""")]
    [InlineData("""{"apps":[{"name":"\uD800"}]}""")]
    public void Lista_de_apps_que_nao_se_entende_nao_muda(string apps)
    {
        SunshineSetup.Plan(string.Empty, apps, Folder, Both).ShouldBeNull();
        SunshineSetup.Undo(string.Empty, apps, [], _ => false).ShouldBeNull();
    }

    [Fact]
    public void App_sem_nome_ou_que_nao_e_app_fica_como_esta()
    {
        const string apps = """{"apps":["x",3,{"cmd":"Playnite.FullscreenApp.exe"},{"name":7,"cmd":"Playnite.FullscreenApp.exe"}]}""";

        SunshineSetup.Plan(string.Empty, apps, Folder, Both)!.Apps.ShouldBe(apps);
    }

    // Sunshine reads "$" as the beginning of a variable, "#" as a comment and brackets as the end of the list.
    [Theory]
    [InlineData(@"C:\Users\a$b\bin", 0)]
    // Not a full folder of this PC: the command would not be found.
    [InlineData(@"GameStreamingHelper\bin", 0)]
    [InlineData(@"\\casa\perfil\bin", 0)]
    [InlineData(@"C:\Users\a#b\bin", 1)]
    [InlineData(@"C:\Users\a]b\bin", 1)]
    public void Pasta_que_o_Sunshine_leria_errado_nao_vai_para_o_arquivo(string folder, int expected)
    {
        string old = @"C:\A\GameStreamingHelper.Trigger.exe start";
        string conf = "global_prep_cmd = " + Preps(Prep(old, string.Empty));

        var plan = SunshineSetup.Plan(conf, Apps(App("P", Playnite, Prep(old, string.Empty))), folder, Both)!;

        plan.Conf.ShouldBe(conf);
        plan.Changes.Count.ShouldBe(expected);
    }

    [Fact]
    public void Diz_quando_o_Sunshine_guarda_os_apps_em_outro_arquivo()
    {
        SunshineSetup.KeepsAppsElsewhere("file_apps = D:/x.json").ShouldBeTrue();
        SunshineSetup.KeepsAppsElsewhere("# file_apps = D:/x.json").ShouldBeFalse();
    }

    public static TheoryData<string, string> Files() => new()
    {
        { string.Empty, AppsAsWritten },
        { "dd_configuration_option = ensure_active # minha tela\nencoder = nvenc\n", AppsAsWritten },
        { "dd_configuration_option = ensure_only_display", Apps(App("Playnite", Playnite), App("Sala", Playnite, Prep("a", "b"))) },
        {
            "global_prep_cmd = " + Preps(Prep(@"C:\A\SunshineHelper.Trigger.exe start", @"C:\A\SunshineHelper.Trigger.exe end"), Prep("x", "y")) + "\nfps = [30, 60]\n",
            Apps(App("Playnite", @"C:\A\SunshineHelper.LaunchWait.exe " + Playnite))
        },
        {
            "a = 1\r\n",
            Apps(
                App("Playnite", @"C:\A\GameStreamingHelper.LaunchWait.exe " + Playnite, Prep("antes", ""), Prep(@"C:\A\GameStreamingHelper.Trigger.exe start", @"C:\A\GameStreamingHelper.Trigger.exe end", "\"false\"")),
                App("Desktop", ""))
        },
    };

    [Theory]
    [MemberData(nameof(Files))]
    public void Aplicar_de_novo_nao_muda_nada_e_desfazer_devolve_como_era(string conf, string apps)
    {
        var plan = SunshineSetup.Plan(conf, apps, Folder, Both)!;
        plan.Changes.ShouldNotBeEmpty();

        SunshineSetup.Plan(plan.Conf, plan.Apps, Folder, Both)!.Changes.ShouldBeEmpty();

        var undone = SunshineSetup.Undo(plan.Conf, plan.Apps, plan.Changes, _ => false)!;
        undone.Changes.Count.ShouldBe(plan.Changes.Count);
        undone.Conf.ShouldBe(conf);
        Meaning(undone.Apps!).ShouldBe(Meaning(apps));
    }

    [Fact]
    public void Desfazer_duas_mudancas_de_pasta_volta_a_primeira()
    {
        string apps = Apps(App("P", Playnite, Prep(@"C:\A\GameStreamingHelper.Trigger.exe start", string.Empty)));
        var first = SunshineSetup.Plan(string.Empty, apps, @"D:\B", Both)!;
        var second = SunshineSetup.Plan(string.Empty, first.Apps, Folder, Both)!;

        SunshineSetup.Undo(string.Empty, second.Apps, [.. first.Changes, .. second.Changes], _ => false)!.Apps.ShouldBe(apps);
    }

    [Fact]
    public void Desfazer_nao_mexe_no_que_a_pessoa_mudou_depois()
    {
        var plan = SunshineSetup.Plan("dd_configuration_option = ensure_active\n", Apps(App("P", Playnite)), Folder, Both)!;
        const string conf = "dd_configuration_option = ensure_primary\n";
        string apps = Apps(App("P", "outro.exe", Prep(Trigger + " start", "meu.exe")), App("Novo", "x"));

        var undone = SunshineSetup.Undo(conf, apps, plan.Changes, _ => false)!;

        undone.Changes.ShouldBeEmpty();
        undone.Conf.ShouldBe(conf);
        undone.Apps.ShouldBe(apps);
    }

    // Any program of the person may have put another file in the place of the Trigger since then.
    [Theory]
    [InlineData(@"C:\A\GameStreamingHelper.Trigger.exe", 1)]
    [InlineData(Folder + @"\GameStreamingHelper.Trigger.exe", 0)]
    public void Desfazer_nao_devolve_o_administrador_ao_Trigger(string trigger, int expected)
    {
        string preparation = Prep($"\"{trigger}\" start", $"\"{trigger}\" end", "true");
        var plan = SunshineSetup.Plan("global_prep_cmd = " + Preps(preparation), Apps(App("P", Playnite, preparation)), Folder, Both)!;
        plan.Changes.Count.ShouldBe(2);

        var undone = SunshineSetup.Undo(plan.Conf, plan.Apps, plan.Changes, _ => false)!;

        undone.Changes.Count.ShouldBe(expected * 2);
        Preparations(undone.Apps!, "P").ShouldBe([($"\"{trigger}\" start", $"\"{trigger}\" end", false)]);
        undone.Conf.ShouldBe("global_prep_cmd = " + Preps(Prep($"\"{trigger}\" start", $"\"{trigger}\" end")));
    }

    [Theory]
    [InlineData("", "amd_max_au_size = 6400000\nav1_mode = 1\n")]
    [InlineData("gamepad = x360\r\n", "gamepad = x360\r\namd_max_au_size = 6400000\r\nav1_mode = 1\r\n")]
    // What the person chose stays, even another value.
    [InlineData("av1_mode = 2\n", "av1_mode = 2\namd_max_au_size = 6400000\n")]
    [InlineData("amd_max_au_size = 0\n", "amd_max_au_size = 0\nav1_mode = 1\n")]
    public void Placa_AMD_ganha_so_o_ajuste_de_video_que_falta_e_desfazer_tira(string conf, string expected)
    {
        var plan = SunshineSetup.Plan(conf, null, Folder, SunshineParts.Video)!;

        plan.Conf.ShouldBe(expected);
        plan.Changes.ShouldAllBe(change => change.Before == null && SunshineSetup.PartOf(change) == SunshineParts.Video);
        SunshineSetup.Plan(plan.Conf, null, Folder, SunshineParts.Video)!.Changes.ShouldBeEmpty();
        var undone = SunshineSetup.Undo(plan.Conf, null, plan.Changes, _ => false)!;
        undone.Conf.ShouldBe(conf);
        undone.Changes.Count.ShouldBe(plan.Changes.Count);
    }

    [Theory]
    [InlineData("", "gamepad = x360\ngamepad_driver = vigembus\n")]
    [InlineData("gamepad = x360\r\n", "gamepad = x360\r\ngamepad_driver = vigembus\r\n")]
    // Unlike the video, another value does not work: the overlay only reads this controller (ADR 0042).
    [InlineData("gamepad = ds4 # meu\ngamepad_driver = all\n", "gamepad = x360 # meu\ngamepad_driver = vigembus\n")]
    public void O_controle_passa_a_ser_o_que_o_overlay_le_e_desfazer_devolve(string conf, string expected)
    {
        var plan = SunshineSetup.Plan(conf, null, Folder, SunshineParts.Controller)!;

        plan.Conf.ShouldBe(expected);
        plan.Changes.ShouldAllBe(change => SunshineSetup.PartOf(change) == SunshineParts.Controller);
        SunshineSetup.Plan(plan.Conf, null, Folder, SunshineParts.Controller)!.Changes.ShouldBeEmpty();
        VirtualGamepadRule.Evaluate(SunshineSetup.Plan(string.Empty, null, Folder, SunshineParts.Controller)!.Conf, driverInstalled: true).IsOk.ShouldBeTrue("the check of the app agrees");
        SunshineSetup.Undo(plan.Conf, null, plan.Changes, _ => false)!.Conf.ShouldBe(conf);
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("min_log_level = 2\n", "2")]
    [InlineData("min_log_level = info\n", "info")]
    [InlineData("min_log_level = none\n", "none")]
    public void O_registro_passa_a_ter_o_que_o_app_le_e_desfazer_devolve(string conf, string? before)
    {
        var plan = SunshineSetup.Plan(conf, null, Folder, SunshineParts.Log)!;

        plan.Changes.ShouldHaveSingleItem().ShouldBe(new SunshineChange(SunshineChangeKind.Option, "min_log_level", before, "1"));
        SunshineSetup.PartOf(plan.Changes[0]).ShouldBe(SunshineParts.Log);
        plan.Conf.ShouldBe("min_log_level = 1\n");
        SunshineLogLevelCheck.Evaluate(plan.Conf.Split('\n')).ShouldBe(LogLevelVerdict.Sufficient, "the check of the app agrees");
        SunshineSetup.Undo(plan.Conf, null, plan.Changes, _ => false)!.Conf.ShouldBe(conf);
    }

    // More than the app needs, or the same in another word.
    [Theory]
    [InlineData("min_log_level = 0")]
    [InlineData("min_log_level = 1 # para o app")]
    [InlineData("min_log_level = debug")]
    [InlineData("min_log_level = verbose")]
    public void Registro_que_ja_tem_o_bastante_fica_como_esta(string conf) =>
        SunshineSetup.Plan(conf, null, Folder, SunshineParts.Log)!.Changes.ShouldBeEmpty();

    [Fact]
    public void Sem_a_parte_do_video_o_video_nao_muda() => SunshineSetup.Plan(string.Empty, null, Folder, Both)!.Changes.ShouldBeEmpty();

    [Fact]
    public void Desfazer_o_video_nao_mexe_no_que_a_pessoa_mudou_depois()
    {
        var plan = SunshineSetup.Plan(string.Empty, null, Folder, SunshineParts.Video)!;
        plan.Changes.Count.ShouldBe(2);

        // One has another value now; the other one was taken out.
        var undone = SunshineSetup.Undo("amd_max_au_size = 8000000\n", null, plan.Changes, _ => false)!;

        undone.Changes.ShouldBeEmpty();
        undone.Conf.ShouldBe("amd_max_au_size = 8000000\n");
    }

    // The person ticked "Run as administrator" on the application after the change.
    [Fact]
    public void Desfazer_nao_troca_o_comando_de_um_app_que_hoje_roda_como_administrador()
    {
        string apps = Apps(App("P", @"C:\A\GameStreamingHelper.LaunchWait.exe " + Playnite, Prep(Trigger + " start", Trigger + " end")));
        var plan = SunshineSetup.Plan(string.Empty, apps, Folder, Both)!;
        string now = plan.Apps!.Replace("\"name\": \"P\"", "\"name\": \"P\", \"elevated\": true", StringComparison.Ordinal);

        var undone = SunshineSetup.Undo(string.Empty, now, plan.Changes, _ => false)!;

        undone.Changes.ShouldBeEmpty();
        undone.Apps.ShouldBe(now);
    }

    [Fact]
    public void Sem_o_que_foi_mudado_nao_ha_o_que_desfazer()
    {
        string old = @"C:\A\GameStreamingHelper.Trigger.exe start";
        string conf = "global_prep_cmd = " + Preps(Prep(old, string.Empty));
        string apps = Apps(App("P", @"C:\A\GameStreamingHelper.LaunchWait.exe " + Playnite, Prep(old, string.Empty)));
        var plan = SunshineSetup.Plan(conf, apps, Folder, Both)!;
        plan.Changes.Count.ShouldBe(3);

        var undone = SunshineSetup.Undo(string.Empty, null, plan.Changes, _ => false)!;

        undone.Changes.ShouldBeEmpty();
        undone.Conf.ShouldBeEmpty();
        undone.Apps.ShouldBeNull();
        SunshineSetup.Undo(string.Empty, Apps(App("Outro", "x")), plan.Changes, _ => false)!.Changes.ShouldBeEmpty();
    }

    // Written by hand: the page of Sunshine always writes the two.
    [Fact]
    public void Comando_sem_a_parte_do_fim_continua_sem_ela()
    {
        const string apps = """{"apps":[{"name":"P","prep-cmd":[{"do":"\"C:\\A\\GameStreamingHelper.Trigger.exe\" start"}]}]}""";

        var plan = SunshineSetup.Plan(string.Empty, apps, Folder, Both)!;

        plan.Changes.ShouldHaveSingleItem().ShouldBe(new SunshineChange(
            SunshineChangeKind.Preparation, "P", @"""C:\A\GameStreamingHelper.Trigger.exe"" start", Trigger + " start"));
        SunshineSetup.Undo(string.Empty, plan.Apps, plan.Changes, _ => false)!.Apps.ShouldBe(apps);
    }

    // The page of Sunshine takes out of the file what is as it comes from the factory.
    [Fact]
    public void Desfazer_repoe_a_opcao_que_a_pagina_do_Sunshine_tirou_do_arquivo()
    {
        var plan = SunshineSetup.Plan("dd_configuration_option = ensure_active\n", null, Folder, Both)!;

        SunshineSetup.Undo("encoder = nvenc\n", null, plan.Changes, _ => false)!.Conf.ShouldBe("encoder = nvenc\ndd_configuration_option = ensure_active\n");
    }

    // P3: a command that does not run keeps the stream from opening.
    [Fact]
    public void Desfazer_nao_volta_para_um_programa_que_nao_existe_mais()
    {
        const string gone = @"C:\A\GameStreamingHelper.Trigger.exe";
        string apps = Apps(App("P", @"D:\B\GameStreamingHelper.LaunchWait.exe " + Playnite, Prep(gone + " start", gone + " end")));
        var plan = SunshineSetup.Plan(string.Empty, apps, Folder, Both)!;

        var undone = SunshineSetup.Undo(string.Empty, plan.Apps, plan.Changes, path => path == gone)!;

        undone.Changes.ShouldHaveSingleItem().Kind.ShouldBe(SunshineChangeKind.Command);
        Preparations(undone.Apps!, "P").ShouldBe([(Trigger + " start", Trigger + " end", false)]);
    }

    // The same when applying: checked before anything is written.
    [Fact]
    public void Diz_quando_a_mudanca_rodaria_um_programa_que_nao_existe()
    {
        var plan = SunshineSetup.Plan("dd_configuration_option = ensure_active", Apps(App("P", Playnite)), Folder, Both)!;

        SunshineSetup.RunsWhatIsNotThere(plan, _ => false).ShouldBeFalse();
        SunshineSetup.RunsWhatIsNotThere(plan, path => path == Folder + @"\GameStreamingHelper.Trigger.exe").ShouldBeTrue();
    }

    [Theory]
    [InlineData(0, "b,c")]
    [InlineData(1, "a,c")]
    [InlineData(2, "a,b")]
    public void Tirar_o_que_foi_acrescentado_nao_estraga_a_lista(int place, string left)
    {
        List<string> preparations = [Prep("a", ""), Prep("b", ""), Prep("c", "")];
        preparations[place] = Prep(Trigger + " start", Trigger + " end");
        SunshineChange added = new(SunshineChangeKind.Preparation, "P", null, Trigger + " start", null, Trigger + " end");

        var undone = SunshineSetup.Undo(string.Empty, Apps(App("P", Playnite, [.. preparations])), [added], _ => false)!;

        string.Join(',', Preparations(undone.Apps!, "P").Select(one => one.Do)).ShouldBe(left);
    }

    private static string Apps(params string[] apps) => $$"""{"apps": [{{string.Join(", ", apps)}}], "env": {} }""";

    private static string App(string name, string command, params string[] preparations) =>
        $$"""{"name": {{Quoted(name)}}, "cmd": {{Quoted(command)}}, "prep-cmd": {{Preps(preparations)}}}""";

    private static string Preps(params string[] preparations) => "[" + string.Join(", ", preparations) + "]";

    private static string Prep(string start, string undo, string elevated = "false") =>
        $$"""{"do": {{Quoted(start)}}, "elevated": {{elevated}}, "undo": {{Quoted(undo)}}}""";

    private static string Quoted(string text) => "\"" + text.Replace(@"\", @"\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";

    private static List<(string? Do, string? Undo, bool Elevated)> Preparations(string apps, string name)
    {
        using var document = JsonDocument.Parse(apps);
        var app = document.RootElement.GetProperty("apps").EnumerateArray().Single(one => one.GetProperty("name").GetString() == name);
        return [.. app.GetProperty("prep-cmd").EnumerateArray().Select(one =>
            (one.GetProperty("do").GetString(), one.GetProperty("undo").GetString(), one.GetProperty("elevated").GetBoolean()))];
    }

    /// <summary>The text without its spaces.</summary>
    private static string Meaning(string apps)
    {
        using var document = JsonDocument.Parse(apps);
        return JsonSerializer.Serialize(document.RootElement);
    }
}
