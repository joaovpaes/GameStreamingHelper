using GameStreamingHelper.Application.Monitoring;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Domain.Monitoring;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Monitoring;

public class MissingTriggerWatchTests
{
    private const string Trigger = "C:/Apps/GameStreamingHelper.Trigger.exe";

    private readonly FakeTriggerFiles _files = new();
    private int _warnings;
    private int _oldNameWarnings;

    [Fact]
    public void Trigger_presente_nao_avisa()
    {
        var watch = NewWatch("C:/Sunshine/config/sunshine.log");

        watch.Check();

        watch.Missing.ShouldBeEmpty();
        _warnings.ShouldBe(0);
    }

    [Fact]
    public void Trigger_sumido_avisa_uma_vez_so()
    {
        var watch = NewWatch("C:/Sunshine/config/sunshine.log");
        _files.Gone = true;

        watch.Check();
        watch.Check();

        watch.Missing.ShouldBe([Trigger]);
        _warnings.ShouldBe(1);
    }

    [Fact]
    public void Trigger_que_volta_e_some_de_novo_avisa_de_novo()
    {
        var watch = NewWatch("C:/Sunshine/config/sunshine.log");
        _files.Gone = true;
        watch.Check();
        _files.Gone = false;
        watch.Check();
        watch.Missing.ShouldBeEmpty();
        _files.Gone = true;

        watch.Check();

        _warnings.ShouldBe(2);
    }

    [Fact]
    public void Arquivo_ilegivel_por_um_momento_nao_repete_o_aviso()
    {
        var watch = NewWatch("C:/Sunshine/config/sunshine.log");
        _files.Gone = true;
        watch.Check();
        _files.Unreadable = true;
        watch.Check();
        _files.Unreadable = false;

        watch.Check();

        _warnings.ShouldBe(1);
    }

    [Fact]
    public void Sem_caminho_do_log_nao_le_nada()
    {
        var watch = NewWatch(logPath: null);
        _files.Gone = true;

        watch.Check();

        _files.Reads.ShouldBe(0);
        _warnings.ShouldBe(0);
    }

    // ADR 0071, item 8: the commands the person pasted in Sunshine still have the old name of the app.
    [Fact]
    public void Comandos_com_o_nome_antigo_avisam_uma_vez_e_voltam_prontos_para_colar()
    {
        _files.Command = "C:/Old/SunshineHelper.Trigger.exe start";
        var watch = NewWatch("C:/Sunshine/config/sunshine.log");

        watch.Check();
        watch.Check();

        watch.OldCommands.ShouldBe([new SunshineCommand(SunshineCommandPlace.Do, null, "\"C:\\New\\GameStreamingHelper.Trigger.exe\" start")]);
        _oldNameWarnings.ShouldBe(1);
    }

    [Fact]
    public void Trigger_antigo_que_sumiu_nao_vira_aviso_de_antivirus()
    {
        // The person deleted the old folder: the way out is the new command, not the antivirus' history.
        _files.Command = "C:/Old/SunshineHelper.Trigger.exe start";
        _files.Gone = true;
        var watch = NewWatch("C:/Sunshine/config/sunshine.log");

        watch.Check();

        watch.Missing.ShouldBeEmpty();
        _warnings.ShouldBe(0);
        _oldNameWarnings.ShouldBe(1);
    }

    [Fact]
    public void Trocar_os_comandos_apaga_o_aviso_e_voltar_ao_antigo_avisa_de_novo()
    {
        _files.Command = "C:/Old/SunshineHelper.Trigger.exe start";
        var watch = NewWatch("C:/Sunshine/config/sunshine.log");
        watch.Check();

        _files.Command = Trigger + " start";
        watch.Check();
        watch.OldCommands.ShouldBeEmpty();

        _files.Command = "C:/Old/SunshineHelper.Trigger.exe start";
        watch.Check();
        _oldNameWarnings.ShouldBe(2);
    }

    [Fact]
    public void Arquivo_ilegivel_por_um_momento_nao_repete_o_aviso_do_nome_antigo()
    {
        _files.Command = "C:/Old/SunshineHelper.Trigger.exe start";
        var watch = NewWatch("C:/Sunshine/config/sunshine.log");
        watch.Check();

        _files.Unreadable = true;
        watch.Check();
        watch.OldCommands.Count.ShouldBe(1);
        _files.Unreadable = false;
        watch.Check();

        _oldNameWarnings.ShouldBe(1);
    }

    private MissingTriggerWatch NewWatch(string? logPath)
    {
        var settings = new CurrentSettingsHolder(AppSettings.CreateDefault() with { SunshineLogPath = logPath });
        var watch = new MissingTriggerWatch(_files, settings, @"C:\New\");
        watch.Disappeared += () => _warnings++;
        watch.OldNameFound += () => _oldNameWarnings++;
        return watch;
    }

    private sealed class FakeTriggerFiles : ITriggerFiles
    {
        public bool Gone { get; set; }

        public bool Unreadable { get; set; }

        public string Command { get; set; } = Trigger + " start";

        public int Reads { get; private set; }

        public string? ReadText(string path)
        {
            Reads++;
            if (Unreadable)
            {
                return null;
            }

            return path.EndsWith("apps.json", StringComparison.Ordinal)
                ? "{\"apps\":[{\"prep-cmd\":[{\"do\":\"" + Command + "\"}]}]}"
                : "min_log_level = 1";
        }

        public bool IsGone(string path) => Gone;
    }
}
