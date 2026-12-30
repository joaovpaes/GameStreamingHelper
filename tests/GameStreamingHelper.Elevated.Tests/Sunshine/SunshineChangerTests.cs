using System.Diagnostics;
using System.Text.Json;
using GameStreamingHelper.Elevated.Sunshine;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Elevated.Tests.Sunshine;

/// <summary>E52b (ADR 0017, section 12), over real files in a throwaway place and a Sunshine that only takes notes: this runs as
/// administrator on the person's PC, so what it refuses matters as much as what it changes.</summary>
public sealed class SunshineChangerTests : IDisposable
{
    private const string Conf = "encoder = amdvce\r\ndd_configuration_option = ensure_active # tela\r\n";
    private const string Apps = """{"apps": [{"name": "Playnite", "cmd": "C:\\Playnite\\Playnite.FullscreenApp.exe"}], "env": {}}""";

    private readonly string _root = Directory.CreateTempSubdirectory("gsh-sunshine-").FullName;
    private readonly string _config;
    private readonly string _programs;
    private readonly string _protected;
    private readonly FakeSunshineService _service = new();

    public SunshineChangerTests()
    {
        _config = Directory.CreateDirectory(Path.Combine(_root, "Sunshine", "config")).FullName;
        _programs = Directory.CreateDirectory(Path.Combine(_root, "bin")).FullName;
        _protected = Path.Combine(_root, "protected");
        File.WriteAllText(Path.Combine(_programs, "GameStreamingHelper.Trigger.exe"), "x");
        File.WriteAllText(Path.Combine(_programs, "GameStreamingHelper.LaunchWait.exe"), "x");
        WriteConfig(Conf, Apps);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Aplica_com_o_Sunshine_parado_e_o_liga_de_novo()
    {
        bool changedWhileStopped = false;
        _service.OnStart = () => changedWhileStopped = ReadConf().Contains("disabled", StringComparison.Ordinal);

        Apply().ShouldBe(SunshineSetupExitCode.Done);

        _service.Calls.ShouldBe(["stop", "start"]);
        changedWhileStopped.ShouldBeTrue();
        ReadConf().ShouldBe("encoder = amdvce\r\ndd_configuration_option = disabled # tela\r\n");
        ReadApps().ShouldContain("GameStreamingHelper.Trigger.exe\\\" start");
        Directory.GetFiles(_config).Select(Path.GetFileName).ShouldBe(["apps.json", "sunshine.conf"], ignoreOrder: true);
    }

    [Fact]
    public void Guarda_a_copia_de_antes_e_desfazer_devolve_os_arquivos()
    {
        Apply();
        Directory.GetFiles(Path.Combine(_protected, "sunshine")).Select(Path.GetFileName).ShouldBe(["apps.json", "changes.json", "sunshine.conf"], ignoreOrder: true);
        File.ReadAllText(Path.Combine(_protected, "sunshine", "sunshine.conf")).ShouldBe(Conf);
        File.ReadAllText(Path.Combine(_protected, "sunshine", "apps.json")).ShouldBe(Apps);

        Undo().ShouldBe(SunshineSetupExitCode.Done);

        ReadConf().ShouldBe(Conf);
        ReadApps().ShouldNotContain("Trigger");
        Directory.Exists(_protected).ShouldBeFalse("nothing is left to undo");
        Undo().ShouldBe(SunshineSetupExitCode.NothingToUndo);
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void Uma_parte_de_cada_vez_e_o_desfazer_tira_as_duas()
    {
        Apply(SunshineParts.Screen).ShouldBe(SunshineSetupExitCode.Done);
        ReadApps().ShouldBe(Apps);
        Apply(SunshineParts.Commands).ShouldBe(SunshineSetupExitCode.Done);

        // The copy is still the one from before the app ever changed anything.
        File.ReadAllText(Path.Combine(_protected, "sunshine", "sunshine.conf")).ShouldBe(Conf);
        Undo().ShouldBe(SunshineSetupExitCode.Done);
        ReadConf().ShouldBe(Conf);
        ReadApps().ShouldNotContain("Trigger");
    }

    [Theory]
    [InlineData(SunshineParts.Video, "amd_max_au_size = 6400000\r\nav1_mode = 1\r\n")]
    [InlineData(SunshineParts.Controller, "gamepad = x360\r\ngamepad_driver = vigembus\r\n")]
    [InlineData(SunshineParts.Log, "min_log_level = 1\r\n")]
    public void Cada_ajuste_entra_quando_pedido_e_o_desfazer_tira(SunshineParts parts, string added)
    {
        Apply(parts).ShouldBe(SunshineSetupExitCode.Done);
        ReadConf().ShouldBe(Conf + added);
        ReadApps().ShouldBe(Apps);

        Undo().ShouldBe(SunshineSetupExitCode.Done);
        ReadConf().ShouldBe(Conf);
    }

    [Fact]
    public void Nada_a_mudar_nao_para_o_Sunshine()
    {
        Apply();
        _service.Calls.Clear();

        Apply().ShouldBe(SunshineSetupExitCode.Done);

        _service.Calls.ShouldBeEmpty();
    }

    [Fact]
    public void Arquivo_diferente_do_que_a_pessoa_viu_nao_muda()
    {
        string seen = Fingerprint();
        WriteConfig(Conf + "fps = [30]\n", Apps);

        ((SunshineSetupExitCode)Changer().Apply(seen, SunshineParts.All)).ShouldBe(SunshineSetupExitCode.Changed);

        _service.Calls.ShouldBeEmpty();
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void Mudanca_feita_pela_pagina_do_Sunshine_enquanto_ele_parava_nao_se_perde()
    {
        const string saved = Conf + "fps = [30]\n";
        _service.OnStop = () => WriteConfig(saved, Apps);

        Apply().ShouldBe(SunshineSetupExitCode.Changed);

        ReadConf().ShouldBe(saved);
        _service.Calls.ShouldBe(["stop", "start"]);
        Directory.Exists(_protected).ShouldBeFalse("nothing was changed, so there is nothing to undo");
    }

    [Fact]
    public void Com_transmissao_nao_para_nem_muda_nada()
    {
        _service.StreamOn = true;

        Apply().ShouldBe(SunshineSetupExitCode.StreamOn);

        _service.Calls.ShouldBeEmpty();
        ReadConf().ShouldBe(Conf);
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void Sunshine_que_nao_para_fica_como_estava_e_ligado()
    {
        _service.StopAnswer = null;

        Apply().ShouldBe(SunshineSetupExitCode.NotStopped);

        _service.Calls.ShouldBe(["stop", "start"]);
        ReadConf().ShouldBe(Conf);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Diz_quando_o_Sunshine_ficou_fechado(bool stops)
    {
        _service.StopAnswer = stops ? true : null;
        _service.StartAnswers = new Queue<bool>([false, false]);

        Apply().ShouldBe(SunshineSetupExitCode.NotRunning);

        ReadConf().ShouldBe(Conf);
        ReadApps().ShouldBe(Apps);
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void Sunshine_que_ja_estava_parado_continua_parado()
    {
        _service.StopAnswer = false;

        Apply().ShouldBe(SunshineSetupExitCode.Done);

        _service.Calls.ShouldBe(["stop"]);
        ReadConf().ShouldContain("disabled");
    }

    [Fact]
    public void Se_o_Sunshine_nao_liga_com_a_mudanca_os_arquivos_voltam()
    {
        _service.StartAnswers = new Queue<bool>([false, true]);

        Apply().ShouldBe(SunshineSetupExitCode.NotStarted);

        _service.Calls.ShouldBe(["stop", "start", "start"]);
        ReadConf().ShouldBe(Conf);
        ReadApps().ShouldBe(Apps);
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void Se_um_dos_arquivos_nao_grava_o_outro_volta_e_o_Sunshine_liga()
    {
        using var held = new FileStream(Path.Combine(_config, "apps.json"), FileMode.Open, FileAccess.Read, FileShare.Read);

        Apply().ShouldBe(SunshineSetupExitCode.NotWritten);

        ReadConf().ShouldBe(Conf);
        _service.Calls.ShouldBe(["stop", "start"]);
        Directory.Exists(_protected).ShouldBeFalse();
        Directory.GetFiles(_config).Length.ShouldBe(2, "nothing of ours is left beside them");
    }

    // The list of changes and the copy are the only way back: they are not thrown away while a change is there.
    [Fact]
    public void Se_nem_a_volta_grava_o_registro_fica_e_o_desfazer_resolve()
    {
        FileStream? held = null;
        _service.StartAnswers = new Queue<bool>([false, true]);
        _service.OnStart = () => held ??= new FileStream(Path.Combine(_config, "sunshine.conf"), FileMode.Open, FileAccess.Read, FileShare.Read);
        using (held)
        {
            Apply().ShouldBe(SunshineSetupExitCode.NotPutBack);
        }

        held!.Dispose();
        ReadApps().ShouldBe(Apps, "the other one goes back all the same");
        File.ReadAllText(Path.Combine(_protected, "sunshine", "sunshine.conf")).ShouldBe(Conf);
        Undo().ShouldBe(SunshineSetupExitCode.DoneInPart);
        ReadConf().ShouldBe(Conf);
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void Registro_preso_por_outro_programa_nao_esconde_que_desfez()
    {
        Apply();
        using (new FileStream(Path.Combine(_protected, "sunshine", "changes.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Undo().ShouldBe(SunshineSetupExitCode.Done);
        }

        ReadConf().ShouldBe(Conf);
        Undo().ShouldBe(SunshineSetupExitCode.DoneInPart, "there was nothing left to take back");
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void Um_erro_inesperado_ao_parar_nao_deixa_o_Sunshine_desligado()
    {
        _service.OnStop = () => throw new InvalidOperationException();

        Should.Throw<InvalidOperationException>(() => Apply());

        _service.Calls.ShouldBe(["stop", "start"]);
        ReadConf().ShouldBe(Conf);
    }

    // Any program of the person may have put another file in its place.
    [Fact]
    public void Desfazer_nao_devolve_o_administrador_ao_Trigger()
    {
        string old = Path.Combine(_root, "GameStreamingHelper.Trigger.exe").Replace(@"\", @"\\", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(_root, "GameStreamingHelper.Trigger.exe"), "x");
        WriteConfig(string.Empty, $$"""{"apps": [{"name": "P", "cmd": "", "prep-cmd": [{"do": "{{old}} start", "elevated": true, "undo": ""}]}]}""");
        Apply().ShouldBe(SunshineSetupExitCode.Done);

        Undo().ShouldBe(SunshineSetupExitCode.DoneInPart);

        ReadApps().ShouldBe($$"""{"apps": [{"name": "P", "cmd": "", "prep-cmd": [{"do": "{{old}} start", "elevated": false, "undo": ""}]}]}""");
        Directory.Exists(_protected).ShouldBeFalse();
    }

    // E22b: the application is worked out here, and never comes from who called.
    [Fact]
    public void Cria_o_aplicativo_do_Playnite_e_desfazer_o_tira()
    {
        const string apps = """{"env": {}, "apps": [{"name": "Desktop"}]}""";
        WriteConfig(Conf, apps);

        Apply(SunshineParts.App).ShouldBe(SunshineSetupExitCode.Done);

        ReadConf().ShouldBe(Conf);
        ReadApps().ShouldContain("GameStreamingHelper.LaunchWait.exe\\\" --playnite");
        ReadApps().ShouldContain("GameStreamingHelper.Trigger.exe\\\" start");
        Undo().ShouldBe(SunshineSetupExitCode.Done);
        ReadApps().ShouldBe(apps);
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Theory]
    [InlineData("Trigger")]
    [InlineData("LaunchWait")]
    public void Sem_um_dos_programas_o_aplicativo_nao_e_criado(string program)
    {
        const string apps = """{"env": {}, "apps": []}""";
        WriteConfig(Conf, apps);
        File.Delete(Path.Combine(_programs, $"GameStreamingHelper.{program}.exe"));

        Apply(SunshineParts.App).ShouldBe(SunshineSetupExitCode.ProgramMissing);

        ReadApps().ShouldBe(apps);
        _service.Calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("bin")]
    [InlineData(@"\\casa\perfil\bin")]
    [InlineData("")]
    public void Pasta_de_programas_que_o_Sunshine_nao_acharia_nao_vai_para_os_comandos(string programs)
    {
        var changer = new SunshineChanger(_config, programs, _protected, _ => true, _service);

        ((SunshineSetupExitCode)changer.Apply(Fingerprint(), SunshineParts.App)).ShouldBe(SunshineSetupExitCode.ProgramMissing);
        ((SunshineSetupExitCode)changer.Apply(Fingerprint(), SunshineParts.All)).ShouldBe(SunshineSetupExitCode.ProgramMissing);

        ReadConf().ShouldBe(Conf);
        _service.Calls.ShouldBeEmpty();
    }

    [Fact]
    public void O_estado_do_servico_vem_do_Windows()
    {
        WindowsServiceState.Of("EventLog").ShouldBe(ServiceState.Running);
        WindowsServiceState.Of("gsh-no-such-service").ShouldBeNull();
    }

    // P3: Sunshine opens no stream when a command does not run.
    [Fact]
    public void Sem_o_Trigger_na_pasta_dele_os_comandos_nao_entram()
    {
        File.Delete(Path.Combine(_programs, "GameStreamingHelper.Trigger.exe"));

        Apply().ShouldBe(SunshineSetupExitCode.ProgramMissing);
        Apply(SunshineParts.Screen).ShouldBe(SunshineSetupExitCode.Done);

        ReadApps().ShouldBe(Apps);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("")]
    public void Lista_de_apps_estragada_nao_muda(string apps)
    {
        WriteConfig(Conf, apps);

        Apply().ShouldBe(SunshineSetupExitCode.Unreadable);

        ReadConf().ShouldBe(Conf);
        ReadApps().ShouldBe(apps);
        _service.Calls.ShouldBeEmpty();
    }

    [Fact]
    public void Texto_que_nao_e_UTF8_nao_muda()
    {
        byte[] old = [.. "name = "u8, 0xE9, (byte)'\n'];
        File.WriteAllBytes(Path.Combine(_config, "sunshine.conf"), old);

        ((SunshineSetupExitCode)Changer().Apply(new string('0', 64), SunshineParts.All)).ShouldBe(SunshineSetupExitCode.Unreadable);

        File.ReadAllBytes(Path.Combine(_config, "sunshine.conf")).ShouldBe(old);
    }

    [Fact]
    public void Sem_arquivo_nenhum_nao_ha_o_que_mudar()
    {
        File.Delete(Path.Combine(_config, "sunshine.conf"));
        File.Delete(Path.Combine(_config, "apps.json"));

        Apply().ShouldBe(SunshineSetupExitCode.Done);

        Directory.GetFiles(_config).ShouldBeEmpty();
    }

    [Fact]
    public void Apps_guardados_em_outro_arquivo_ficam_de_fora()
    {
        WriteConfig("file_apps = D:/outro.json\n" + Conf, Apps);

        Apply().ShouldBe(SunshineSetupExitCode.Done);

        ReadConf().ShouldContain("disabled");
        ReadApps().ShouldBe(Apps);
    }

    [Fact]
    public void O_que_a_pessoa_mudou_depois_fica_e_o_resto_e_desfeito()
    {
        Apply();
        WriteConfig("dd_configuration_option = ensure_primary\n", ReadApps());

        Undo().ShouldBe(SunshineSetupExitCode.DoneInPart);

        ReadConf().ShouldBe("dd_configuration_option = ensure_primary\n");
        ReadApps().ShouldNotContain("Trigger");
        Undo().ShouldBe(SunshineSetupExitCode.NothingToUndo);
    }

    [Fact]
    public void Desfazer_tambem_espera_a_transmissao_e_pode_ser_repetido()
    {
        Apply();
        _service.StreamOn = true;
        Undo().ShouldBe(SunshineSetupExitCode.StreamOn);
        _service.StreamOn = false;

        Undo().ShouldBe(SunshineSetupExitCode.Done);

        ReadConf().ShouldBe(Conf);
    }

    [Fact]
    public void Registro_que_nao_se_entende_nao_e_apagado()
    {
        string record = Path.Combine(Directory.CreateDirectory(Path.Combine(_protected, "sunshine")).FullName, "changes.json");
        File.WriteAllText(record, """{"Version": 99, "Changes": []}""");

        Apply().ShouldBe(SunshineSetupExitCode.Unreadable);
        Undo().ShouldBe(SunshineSetupExitCode.Unreadable);

        File.ReadAllText(record).ShouldContain("99");
        _service.Calls.ShouldBeEmpty();
    }

    [Fact]
    public void O_que_mais_mora_na_pasta_protegida_fica()
    {
        Directory.CreateDirectory(_protected);
        File.WriteAllText(Path.Combine(_protected, ElevatedCloseContract.ExecutableName), "auxiliary");

        Apply();
        Undo();

        Directory.GetFileSystemEntries(_protected).Select(Path.GetFileName).ShouldBe([ElevatedCloseContract.ExecutableName]);
    }

    [Theory]
    [InlineData("config")]
    [InlineData("above")]
    [InlineData("protected")]
    [InlineData("record")]
    public void Link_no_lugar_de_uma_pasta_para_tudo(string which)
    {
        string elsewhere = Directory.CreateDirectory(Path.Combine(_root, "elsewhere")).FullName;
        string link = which switch
        {
            "config" => _config,
            "above" => Path.GetDirectoryName(_config)!,
            "protected" => _protected,
            _ => Path.Combine(_protected, "sunshine"),
        };
        if (which is "config" or "above")
        {
            Directory.Delete(elsewhere);
            Directory.Move(link, elsewhere);
        }
        else if (which == "record")
        {
            Directory.CreateDirectory(_protected);
        }

        string[] before = Contents(elsewhere);
        Junction(link, elsewhere);
        try
        {
            int code = Changer().Apply(new SunshineFiles(Conf, Apps).Fingerprint, SunshineParts.All);

            code.ShouldBeOneOf((int)SunshineSetupExitCode.NotWritten, (int)ElevatedCloseSetupExitCode.UnsafeFolder);
            Contents(elsewhere).ShouldBe(before);
            _service.Calls.ShouldBeEmpty();
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public void Pasta_que_nao_se_consegue_trancar_para_tudo()
    {
        var changer = new SunshineChanger(_config, _programs, _protected, _ => false, _service);

        changer.Apply(Fingerprint(), SunshineParts.All).ShouldBe((int)ElevatedCloseSetupExitCode.UnsafeFolder);

        ReadConf().ShouldBe(Conf);
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void O_recem_instalado_abre_primeiro_para_escrever_os_arquivos_dele()
    {
        Directory.Delete(_config, recursive: true);
        _service.OnStart = () =>
        {
            _service.OnStart = null;
            Directory.CreateDirectory(_config);
            WriteConfig(string.Empty, Apps);
        };

        ApplyToNew().ShouldBe(SunshineSetupExitCode.Done);

        _service.Calls.ShouldBe(["start", "stop", "start"]);
        ReadConf().ShouldBe("min_log_level = 1\n");
        ReadApps().ShouldContain("GameStreamingHelper.Trigger.exe");
        Undo().ShouldBe(SunshineSetupExitCode.Done);
        ReadConf().ShouldBeEmpty();
        ReadApps().ShouldNotContain("Trigger");
    }

    // E22: it writes the list by itself, and the application only goes in a list that is there.
    [Fact]
    public async Task O_recem_instalado_tem_tempo_para_escrever_a_lista_de_aplicativos()
    {
        string list = Path.Combine(_config, "apps.json");
        File.Delete(list);
        var written = Task.CompletedTask;
        _service.OnStart = () =>
        {
            _service.OnStart = null;
            written = Task.Run(() =>
            {
                Thread.Sleep(300);
                File.WriteAllText(list + ".new", """{"apps":[{"name":"Desktop"}]}""");
                File.Move(list + ".new", list);
            });
        };

        Changer().ApplyToNew(SunshineParts.App).ShouldBe((int)SunshineSetupExitCode.Done);

        await written;
        ReadApps().ShouldContain("--playnite");
    }

    // E13e: a fixed name and a fixed command, and never as administrator.
    [Fact]
    public void O_aplicativo_do_resgate_entra_sem_administrador_e_sai_ao_desfazer()
    {
        Apply(SunshineParts.Rescue).ShouldBe(SunshineSetupExitCode.Done);

        using (var list = JsonDocument.Parse(ReadApps()))
        {
            var app = list.RootElement.GetProperty("apps").EnumerateArray().Last();
            app.GetProperty("name").GetString().ShouldBe(SunshineSetup.RescueApp);
            app.GetProperty("cmd").GetString().ShouldBe($"\"{Path.Combine(_programs, "GameStreamingHelper.LaunchWait.exe")}\" --rescue");
            app.TryGetProperty("elevated", out _).ShouldBeFalse();
            app.GetProperty("prep-cmd").EnumerateArray().ShouldHaveSingleItem().GetProperty("elevated").GetBoolean().ShouldBeFalse();
        }

        Undo().ShouldBe(SunshineSetupExitCode.Done);
        ReadApps().ShouldBe(Apps);
    }

    // E13g: which file it is comes from the name of the cover and from the folder this side finds by itself.
    [Fact]
    public void A_capa_escolhida_aponta_para_a_pasta_dos_programas_e_sai_ao_desfazer()
    {
        Apply(SunshineParts.PlayniteScreen).ShouldBe(SunshineSetupExitCode.Done);

        using (var list = JsonDocument.Parse(ReadApps()))
        {
            list.RootElement.GetProperty("apps").EnumerateArray()
                .Where(app => app.TryGetProperty("image-path", out var picture) && picture.GetString() == Path.Combine(_programs, "covers", "playnitescreen.png"))
                .ShouldHaveSingleItem();
        }

        Undo().ShouldBe(SunshineSetupExitCode.Done);
        ReadApps().ShouldBe(Apps);
    }

    [Theory]
    [InlineData("GameStreamingHelper.LaunchWait.exe")]
    [InlineData("GameStreamingHelper.Trigger.exe")]
    public void Sem_os_programas_o_aplicativo_do_resgate_nao_entra(string program)
    {
        File.Delete(Path.Combine(_programs, program));

        Apply(SunshineParts.Rescue).ShouldBe(SunshineSetupExitCode.ProgramMissing);

        ReadApps().ShouldBe(Apps);
        _service.Calls.ShouldBeEmpty();
    }

    [Fact]
    public void A_lista_que_nao_aparece_nao_prende_o_resto()
    {
        File.Delete(Path.Combine(_config, "apps.json"));

        Changer().ApplyToNew(SunshineParts.App | SunshineParts.Log).ShouldBe((int)SunshineSetupExitCode.Done);

        ReadConf().ShouldContain("min_log_level = 1");
        File.Exists(Path.Combine(_config, "apps.json")).ShouldBeFalse();
    }

    [Fact]
    public void Sem_a_pasta_do_Sunshine_nada_e_feito()
    {
        string seen = Fingerprint();
        Directory.Delete(_config, recursive: true);

        Changer().Apply(seen, SunshineParts.All).ShouldBe((int)SunshineSetupExitCode.NotFound);
        Changer().Undo(seen).ShouldBe((int)SunshineSetupExitCode.NotFound);
        _service.Calls.ShouldBeEmpty();
        ApplyToNew().ShouldBe(SunshineSetupExitCode.NotFound);

        Directory.Exists(_config).ShouldBeFalse();
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void O_recem_instalado_que_ainda_escrevia_e_lido_de_novo()
    {
        _service.OnStop = () =>
        {
            _service.OnStop = null;
            WriteConfig("fps = [30]\n", Apps);
        };

        ApplyToNew().ShouldBe(SunshineSetupExitCode.Done);

        _service.Calls.ShouldBe(["start", "stop", "start", "stop", "start"]);
        ReadConf().ShouldBe("fps = [30]\nmin_log_level = 1\n");
        File.ReadAllText(Path.Combine(_protected, "sunshine", "sunshine.conf")).ShouldBe("fps = [30]\n");
    }

    [Fact]
    public void O_recem_instalado_que_nao_para_de_escrever_fica_como_esta()
    {
        int written = 0;
        _service.OnStop = () => WriteConfig("fps = [" + ++written + "]\n", Apps);

        ApplyToNew().ShouldBe(SunshineSetupExitCode.Changed);

        written.ShouldBe(3);
        ReadConf().ShouldBe("fps = [3]\n");
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Fact]
    public void O_recem_instalado_que_nao_abre_fica_como_esta()
    {
        _service.StartAnswers.Enqueue(false);

        ApplyToNew().ShouldBe(SunshineSetupExitCode.NotRunning);

        _service.Calls.ShouldBe(["start"]);
        ReadConf().ShouldBe(Conf);
        Directory.Exists(_protected).ShouldBeFalse();
    }

    [Theory]
    [InlineData()]
    [InlineData("set-up-sunshine")]
    [InlineData("set-up-sunshine", "S-1-5-21-1", "ABC")]
    [InlineData("undo-sunshine", "S-1-5-21-1")]
    [InlineData("undo-sunshine", "S-1-5-21-1", "ABC", "screen")]
    public void Pedido_incompleto_ou_com_algo_a_mais_e_recusado(params string[] arguments) =>
        SunshineSetupMode.Run(arguments).ShouldBe((int)ElevatedCloseSetupExitCode.BadArguments);

    [Fact]
    public void Sem_administrador_nada_e_feito()
    {
        Assert.SkipWhen(GameStreamingHelper.Elevated.ElevatedClose.WindowsElevatedProcessSystem.IsCurrentProcessElevated(), "Já é administrador.");

        SunshineSetupMode.Run(["set-up-sunshine", "S-1-5-21-1", "ABC", "screen"]).ShouldBe((int)ElevatedCloseSetupExitCode.NotElevated);
    }

    private SunshineChanger Changer() => new(_config, _programs, _protected, _ => true, _service) { NewListMs = 2_000 };

    private SunshineSetupExitCode Apply(SunshineParts parts = SunshineParts.Screen | SunshineParts.Commands) => (SunshineSetupExitCode)Changer().Apply(Fingerprint(), parts);

    private SunshineSetupExitCode ApplyToNew() => (SunshineSetupExitCode)Changer().ApplyToNew(SunshineParts.Log | SunshineParts.Commands);

    private SunshineSetupExitCode Undo() => (SunshineSetupExitCode)Changer().Undo(Fingerprint());

    private string Fingerprint() =>
        SunshineFiles.From(name => File.Exists(Path.Combine(_config, name)) ? File.ReadAllBytes(Path.Combine(_config, name)) : null)!.Fingerprint;

    private void WriteConfig(string conf, string apps)
    {
        File.WriteAllText(Path.Combine(_config, "sunshine.conf"), conf);
        File.WriteAllText(Path.Combine(_config, "apps.json"), apps);
    }

    private string ReadConf() => File.ReadAllText(Path.Combine(_config, "sunshine.conf"));

    private string ReadApps() => File.ReadAllText(Path.Combine(_config, "apps.json"));

    private static string[] Contents(string folder) => [.. Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Order().Select(file => Path.GetFileName(file) + "=" + File.ReadAllText(file))];

    private static void Junction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, UseShellExecute = false })!;
        process.WaitForExit();
        process.ExitCode.ShouldBe(0);
    }

}
