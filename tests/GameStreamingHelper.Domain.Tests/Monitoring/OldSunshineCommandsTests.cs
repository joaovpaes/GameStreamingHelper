using System.Text.Json;
using GameStreamingHelper.Domain.Monitoring;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Monitoring;

/// <summary>What Sunshine still calls by the app's old name, with the text to paste in its place (ADR 0071, item 8).</summary>
public class OldSunshineCommandsTests
{
    private const string NewFolder = @"D:\New Folder\GSH\";
    private const string NewTrigger = @"""D:\New Folder\GSH\GameStreamingHelper.Trigger.exe""";
    private const string NewGate = @"""D:\New Folder\GSH\GameStreamingHelper.LaunchWait.exe""";

    [Fact]
    public void Os_tres_comandos_do_guia_voltam_prontos_para_colar()
    {
        string conf = Conf(
            @"""C:\Apps\SH\SunshineHelper.Trigger.exe"" start",
            @"""C:\Apps\SH\SunshineHelper.Trigger.exe"" end");
        string apps = Apps("Playnite", @"""C:\Apps\SH\SunshineHelper.LaunchWait.exe"" ""C:\Playnite\Playnite.FullscreenApp.exe""");

        OldSunshineCommands.Find(conf, apps, NewFolder).ShouldBe(
        [
            new SunshineCommand(SunshineCommandPlace.Do, null, NewTrigger + " start"),
            new SunshineCommand(SunshineCommandPlace.Undo, null, NewTrigger + " end"),
            new SunshineCommand(SunshineCommandPlace.Command, "Playnite", NewGate + @" ""C:\Playnite\Playnite.FullscreenApp.exe"""),
        ]);
    }

    // ADR 0028, section 2: the Trigger and the gate have a folder of their own; the app does not.
    [Fact]
    public void Com_a_pasta_fixa_so_o_trigger_e_o_porteiro_apontam_para_ela()
    {
        string conf = Conf(@"C:\Apps\SunshineHelper.Trigger.exe start", @"cmd /c start """" ""C:\Apps\SunshineHelper.exe""");
        string apps = Apps("Playnite", @"C:\Apps\SunshineHelper.LaunchWait.exe x");

        OldSunshineCommands.Find(conf, apps, NewFolder, @"E:\Data\bin").Select(command => command.Text).ShouldBe(
        [
            @"""E:\Data\bin\GameStreamingHelper.Trigger.exe"" start",
            @"cmd /c start """" ""D:\New Folder\GSH\GameStreamingHelper.exe""",
            @"""E:\Data\bin\GameStreamingHelper.LaunchWait.exe"" x",
        ]);
    }

    [Theory]
    [InlineData(@"C:\Apps\Sunshine Helper\SunshineHelper.Trigger.exe start", NewTrigger + " start")]
    [InlineData(@"C:/Apps/sunshinehelper.trigger.exe start", NewTrigger + " start")]
    [InlineData(@"cmd /c C:\Apps\SunshineHelper.Trigger.exe start", "cmd /c " + NewTrigger + " start")]
    [InlineData(@"cmd /c ""C:\Apps\SunshineHelper.Trigger.exe"" start", "cmd /c " + NewTrigger + " start")]
    [InlineData(@"SunshineHelper.Trigger.exe start", NewTrigger + " start")]
    [InlineData(@".\SunshineHelper.Trigger.exe start", NewTrigger + " start")]
    [InlineData(@"\\pc\apps\SunshineHelper.Trigger.exe start", NewTrigger + " start")]
    [InlineData(@"cmd /c start """" ""C:\Apps\SunshineHelper.exe""", @"cmd /c start """" ""D:\New Folder\GSH\GameStreamingHelper.exe""")]
    [InlineData(@"cmd /c start """" C:\Apps\SunshineHelper.exe", @"cmd /c start """" ""D:\New Folder\GSH\GameStreamingHelper.exe""")]
    public void Acha_o_programa_antigo_de_qualquer_jeito_que_esteja_escrito(string old, string expected) =>
        OldSunshineCommands.Find(Conf(old, undo: string.Empty), null, NewFolder).ShouldHaveSingleItem().Text.ShouldBe(expected);

    [Theory]
    [InlineData(@"""D:\New Folder\GSH\GameStreamingHelper.Trigger.exe"" start")]
    [InlineData(@"C:\Apps\MySunshineHelper.Trigger.exe start")]
    [InlineData(@"C:\Apps\SunshineHelper.Trigger.exe.bak start")]
    [InlineData(@"C:\Apps\SunshineHelper.Outro.exe start")]
    [InlineData(@"C:\SunshineHelper\GameStreamingHelper.Trigger.exe start")]
    [InlineData(@"powershell -File C:\meu\script.ps1")]
    public void O_que_nao_e_o_programa_antigo_nao_e_apontado(string command) =>
        OldSunshineCommands.Find(Conf(command, command), Apps("Playnite", command), NewFolder).ShouldBeEmpty();

    [Fact]
    public void O_mesmo_comando_em_dois_aplicativos_aparece_uma_vez_por_aplicativo()
    {
        string old = @"C:\A\SunshineHelper.LaunchWait.exe x";
        string apps = JsonSerializer.Serialize(new
        {
            apps = new object[]
            {
                new Dictionary<string, object> { ["name"] = "Playnite", ["cmd"] = old, ["detached"] = new[] { old, "steam.exe" } },
                new Dictionary<string, object> { ["name"] = "Sala", ["cmd"] = old, ["prep-cmd"] = new[] { new Dictionary<string, string> { ["do"] = @"C:\A\SunshineHelper.Trigger.exe start" } } },
                new Dictionary<string, object> { ["cmd"] = old },
            },
        });

        OldSunshineCommands.Find(null, apps, NewFolder).Select(command => (command.App, command.Place)).ShouldBe(
        [
            ("Playnite", SunshineCommandPlace.Command),
            ("Playnite", SunshineCommandPlace.Detached),
            ("Sala", SunshineCommandPlace.Do),
            ("Sala", SunshineCommandPlace.Command),
            (null, SunshineCommandPlace.Command),
        ]);
    }

    [Fact]
    public void O_comando_repetido_no_mesmo_lugar_aparece_uma_vez()
    {
        string old = @"C:\A\SunshineHelper.Trigger.exe start";

        OldSunshineCommands.Find(Conf(old, string.Empty) + "\n" + Conf(old, string.Empty), null, NewFolder).Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("global_prep_cmd = [", "{")]
    [InlineData("global_prep_cmd = [1]", "{\"apps\":[1,{\"name\":3,\"cmd\":4,\"detached\":5,\"prep-cmd\":2}]}")]
    [InlineData("global_prep_cmd = 3", "{\"apps\":[{\"detached\":[7]}]}")]
    public void Arquivo_ausente_ou_estranho_nao_da_erro(string? conf, string? apps) =>
        OldSunshineCommands.Find(conf, apps, NewFolder).ShouldBeEmpty();

    private static string Conf(string start, string undo) =>
        "global_prep_cmd = " + JsonSerializer.Serialize(new[] { new Dictionary<string, string> { ["do"] = start, ["undo"] = undo } });

    private static string Apps(string name, string command) =>
        JsonSerializer.Serialize(new { apps = new[] { new { name, cmd = command } } });
}
