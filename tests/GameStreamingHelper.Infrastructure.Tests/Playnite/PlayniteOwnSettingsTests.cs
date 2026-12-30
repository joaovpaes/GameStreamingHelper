using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Infrastructure.Health;
using GameStreamingHelper.Infrastructure.Playnite;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Infrastructure.Tests.Playnite;

/// <summary>E22 (ADR 0027): what Playnite wrote about itself, read and never changed.</summary>
public sealed class PlayniteOwnSettingsTests : IDisposable
{
    private readonly string _appData = Directory.CreateTempSubdirectory("gsh-playnite-own-").FullName;
    private readonly string _data;

    public PlayniteOwnSettingsTests() => _data = Path.Combine(_appData, "Playnite");

    public void Dispose() => Directory.Delete(_appData, recursive: true);

    [Fact]
    public void Um_Playnite_que_nunca_foi_aberto_ainda_nao_esta_pronto()
    {
        PlayniteOwnSettings.Read(null, _appData).ShouldBe(new PlayniteOwnFacts(IsSetUp: false, TakesController: null));

        // The extension of this app goes in before the first time it opens.
        Directory.CreateDirectory(Path.Combine(_data, "Extensions"));
        PlayniteOwnSettings.Read(_data, _appData).IsSetUp.ShouldBe(false);
    }

    [Theory]
    [InlineData("""{"FirstTimeWizardComplete": true, "Theme": "Default"}""", """{"EnableGameControllerSupport": true}""", true, true)]
    [InlineData("""{"FirstTimeWizardComplete": false}""", """{"EnableGameControllerSupport": false}""", false, false)]
    [InlineData("""{}""", """{"EnableGameControllerSupport": "no"}""", null, null)]
    [InlineData("""[]""", """{"EnableGame""", null, null)]
    public void Le_o_que_ele_diz_e_nao_adivinha_o_resto(string main, string fullScreen, bool? isSetUp, bool? takesController)
    {
        Directory.CreateDirectory(_data);
        File.WriteAllText(Path.Combine(_data, "config.json"), main);
        File.WriteAllText(Path.Combine(_data, "fullscreenConfig.json"), fullScreen);

        PlayniteOwnSettings.Read(null, _appData).ShouldBe(new PlayniteOwnFacts(isSetUp, takesController));
    }

    [Fact]
    public void A_pasta_configurada_vale_mais_e_a_que_sumiu_nao_diz_nada()
    {
        string portable = Directory.CreateDirectory(Path.Combine(_appData, "Portable")).FullName;
        File.WriteAllText(Path.Combine(portable, "config.json"), """{"FirstTimeWizardComplete": true}""");

        PlayniteOwnSettings.Read(portable, _appData).IsSetUp.ShouldBe(true);
        PlayniteOwnSettings.Read(Path.Combine(_appData, "gone"), _appData).ShouldBe(new PlayniteOwnFacts(null, null));
    }

    [Fact]
    public void O_arquivo_que_o_Playnite_esta_gravando_nao_vira_problema()
    {
        Directory.CreateDirectory(_data);
        using var writing = new FileStream(Path.Combine(_data, "config.json"), FileMode.Create, FileAccess.Write, FileShare.None);

        PlayniteOwnSettings.Read(null, _appData).IsSetUp.ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sem_o_programa_o_botao_diz_que_nao_deu_certo(bool fullScreen)
    {
        new WindowsHealthActions(() => null).OpenPlaynite(fullScreen).ShouldBe(HealthAnswer.Failed);
        new WindowsHealthActions(() => Path.Combine(_appData, "Playnite.FullscreenApp.exe")).OpenPlaynite(fullScreen).ShouldBe(HealthAnswer.Failed);
    }
}
