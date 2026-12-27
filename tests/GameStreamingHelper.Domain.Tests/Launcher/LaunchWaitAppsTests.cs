using GameStreamingHelper.Domain.Launcher;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Launcher;

/// <summary>PV14 (D-SESSAO-APP-DESKTOP): mouse, taskbar and black backdrop only in the stream of the app that Sunshine
/// opens through the gate, never in Desktop or any other app.</summary>
public class LaunchWaitAppsTests
{
    private const string Apps = """
        {
          "env": {},
          "apps": [
            { "name": "Desktop", "image-path": "desktop.png" },
            { "name": "Playnite", "cmd": "\"C:\\Tools\\SH\\GameStreamingHelper.LaunchWait.exe\" \"C:\\Games\\Playnite\\Playnite.FullscreenApp.exe\"" },
            { "name": "Playnite direto", "cmd": "C:\\Games\\Playnite\\Playnite.FullscreenApp.exe" },
            { "name": "Steam Big Picture", "detached": ["steam://open/bigpicture"] }
          ]
        }
        """;

    [Fact]
    public void App_aberto_pelo_porteiro_conta()
    {
        LaunchWaitApps.OpensThroughGate(Apps, "Playnite").ShouldBeTrue();
    }

    [Theory]
    [InlineData("Desktop")]
    [InlineData("Playnite direto")]
    [InlineData("Steam Big Picture")]
    [InlineData("App que nao existe")]
    public void Outros_apps_nao_contam(string name)
    {
        LaunchWaitApps.OpensThroughGate(Apps, name).ShouldBeFalse();
    }

    [Fact]
    public void O_nome_tem_que_ser_igual_ao_do_Sunshine()
    {
        LaunchWaitApps.OpensThroughGate(Apps, "playnite").ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Sem_nome_do_app_nao_conta(string? name)
    {
        LaunchWaitApps.OpensThroughGate(Apps, name).ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{ quebrado")]
    [InlineData("[]")]
    [InlineData("""{ "apps": {} }""")]
    [InlineData("""{ "apps": [ 1, "x", { "name": 2, "cmd": 3 } ] }""")]
    public void Arquivo_ausente_ou_estranho_nao_conta(string? json)
    {
        LaunchWaitApps.OpensThroughGate(json, "Playnite").ShouldBeFalse();
    }

    [Theory]
    [InlineData("C:\\SH\\gamestreaminghelper.launchwait.exe C:\\P\\Playnite.FullscreenApp.exe")]
    [InlineData("C:/SH/GameStreamingHelper.LaunchWait.exe")]
    [InlineData("GameStreamingHelper.LaunchWait.exe \"C:\\P\\Playnite.FullscreenApp.exe\"")]
    public void Caminho_com_barra_normal_minusculas_ou_sem_pasta_conta(string cmd)
    {
        LaunchWaitApps.OpensThroughGate(AppsWith(cmd), "Playnite").ShouldBeTrue();
    }

    [Theory]
    [InlineData("C:\\SH\\MyGameStreamingHelper.LaunchWait.exe")]
    [InlineData("C:\\SH\\GameStreamingHelper.LaunchWait.exe.bak")]
    [InlineData("C:\\SH\\GameStreamingHelper.Trigger.exe")]
    public void Outro_programa_com_nome_parecido_nao_conta(string cmd)
    {
        LaunchWaitApps.OpensThroughGate(AppsWith(cmd), "Playnite").ShouldBeFalse();
    }

    private static string AppsWith(string cmd) =>
        $$"""{ "apps": [ { "name": "Playnite", "cmd": {{System.Text.Json.JsonSerializer.Serialize(cmd)}} } ] }""";
}
