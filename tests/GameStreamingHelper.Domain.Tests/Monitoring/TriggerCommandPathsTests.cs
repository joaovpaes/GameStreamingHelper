using GameStreamingHelper.Domain.Monitoring;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Monitoring;

public class TriggerCommandPathsTests
{
    private const string Trigger = @"C:\Apps\Sunshine Helper\GameStreamingHelper.Trigger.exe";

    private static string Apps(string command) =>
        "{\"apps\":[{\"name\":\"Playnite\",\"prep-cmd\":[{\"do\":"
        + System.Text.Json.JsonSerializer.Serialize(command)
        + "}]}]}";

    [Theory]
    [InlineData("\"C:\\Apps\\Sunshine Helper\\GameStreamingHelper.Trigger.exe\" start")]
    [InlineData("C:\\Apps\\Sunshine Helper\\GameStreamingHelper.Trigger.exe end")]
    [InlineData("cmd /c C:\\Apps\\Sunshine Helper\\GameStreamingHelper.Trigger.exe start")]
    // As the web page saved it on the author's PC, with a stray quote at the end.
    [InlineData("\"C:\\Apps\\Sunshine Helper\\GameStreamingHelper.Trigger.exe\" start\"")]
    public void Acha_o_caminho_no_comando_do_aplicativo(string command) =>
        TriggerCommandPaths.Find(null, Apps(command)).ShouldBe([Trigger]);

    [Theory]
    [InlineData("GameStreamingHelper.Trigger.exe start")]
    [InlineData(".\\GameStreamingHelper.Trigger.exe start")]
    [InlineData("\"C:\\Apps\\GameStreamingHelper.exe\"")]
    [InlineData("C:\\Apps\\GameStreamingHelper.Trigger.exe.bak")]
    [InlineData("C:\\Apps\\OldGameStreamingHelper.Trigger.exe start")]
    public void Ignora_o_que_nao_da_para_conferir(string command) =>
        TriggerCommandPaths.Find(null, Apps(command)).ShouldBeEmpty();

    [Fact]
    public void Acha_o_caminho_no_comando_global_do_sunshine_conf()
    {
        string conf = "min_log_level = debug\r\n"
            + "global_prep_cmd = [{\"do\":\"\\\"C:\\\\Apps\\\\Sunshine Helper\\\\GameStreamingHelper.Trigger.exe\\\" start\",\"undo\":\"\"}]\r\n"
            + "gamepad = x360\r\n";

        TriggerCommandPaths.Find(conf, null).ShouldBe([Trigger]);
    }

    [Fact]
    public void Acha_a_lista_global_escrita_em_varias_linhas()
    {
        string conf = "global_prep_cmd = [\n {\"undo\":\"C:/Apps/GameStreamingHelper.Trigger.exe end\"}\n]\ngamepad = auto\n";

        TriggerCommandPaths.Find(conf, null).ShouldBe(["C:/Apps/GameStreamingHelper.Trigger.exe"]);
    }

    [Fact]
    public void Linha_comentada_nao_vale() =>
        TriggerCommandPaths.Find("# global_prep_cmd = [{\"do\":\"C:/x/GameStreamingHelper.Trigger.exe\"}]", null).ShouldBeEmpty();

    [Fact]
    public void O_mesmo_caminho_nos_dois_arquivos_aparece_uma_vez()
    {
        string conf = "global_prep_cmd = [{\"do\":\"C:/Apps/GameStreamingHelper.Trigger.exe start\"}]";

        TriggerCommandPaths.Find(conf, Apps("c:/apps/gamestreaminghelper.trigger.exe end")).Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("global_prep_cmd = [", "{")]
    [InlineData("global_prep_cmd = 3", "[]")]
    [InlineData("global_prep_cmd = [1]", "{\"apps\":[1,{\"prep-cmd\":2}]}")]
    public void Arquivo_ausente_ou_estranho_nao_da_erro(string? conf, string? apps) =>
        TriggerCommandPaths.Find(conf, apps).ShouldBeEmpty();
}
