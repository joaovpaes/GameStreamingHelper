using FlaUI.Core.AutomationElements;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.UiTests;

/// <summary>
/// E7 (M18): the screens that came with the assistant (E5), through the real window: Health and the first two steps, which only
/// read the PC. They come on (E57), with no switch on the General screen. The runner has no Playnite and no
/// Sunshine, so there is always something to tell. Nothing is ever applied here.
/// Same rule as <see cref="ScreenTests"/>: that a message appears and what lands in settings.json, never the wording.
/// </summary>
[Collection(AppDefinition.Name)]
public class SetupScreenTests(AppFixture app) : PicturedTest
{
    private static void RequireDesktop() =>
        Assert.SkipUnless(AppFixture.Enabled, "Mexe no settings.json de verdade; só roda onde " + AppFixture.EnableVariable + "=1.");

    [Fact]
    public void A_tela_Saude_vem_no_menu_e_diz_o_que_falta()
    {
        RequireDesktop();
        app.Open("NavGeneral");
        app.FindOrNull("Feature.app.setupAssistant", seconds: 0).ShouldBeNull("it is not in testing any more");

        // The PC is read off the window's thread; without Playnite, something needs the person.
        app.Open("NavHealth");
        app.FindOrNull("HealthCalloutTitle", seconds: 60).ShouldNotBeNull("without Playnite there is something to tell");
        app.TextOf("HealthCalloutTitle").ShouldNotBeNullOrWhiteSpace();
        app.TextOf("HealthCalloutText").ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Assistente_abre_sozinho_na_primeira_vez_e_anota()
    {
        RequireDesktop();
        app.AssistantOpenedAlone.ShouldBeTrue();
        File.Exists(AppFixture.AssistantOpenedPath).ShouldBeTrue("so it does not open by itself again");
    }

    [Fact]
    public void Assistente_olha_propoe_volta_e_fecha_sem_mudar_nada()
    {
        RequireDesktop();
        string before = Settings();
        app.Open("NavHealth");
        app.Find("AssistantButton").AsButton().Invoke();
        Window window = app.WindowWith("GoOnButton");

        // First step: what is on the PC. It goes on only after looking.
        AppFixture.Until(() => In(window, "GoOnButton").IsEnabled, seconds: 90).ShouldBeTrue("the look at the PC should end");
        string looked = In(window, "BodyTitle").Name;
        looked.ShouldNotBeNullOrWhiteSpace();
        window.FindFirstDescendant(cf => cf.ByAutomationId("BackButton")).ShouldBeNull();

        // Second step: what would change. The button would apply it now, so it is not pressed again.
        In(window, "GoOnButton").AsButton().Invoke();
        AppFixture.Until(() => In(window, "BodyTitle").Name != looked).ShouldBeTrue("the second step has its own title");

        In(window, "BackButton").AsButton().Invoke();
        AppFixture.Until(() => In(window, "BodyTitle").Name == looked).ShouldBeTrue("back to the first step");

        window.Close();
        AppFixture.Until(() => app.FindOrNull("GoOnButton", seconds: 0) is null).ShouldBeTrue();
        app.TextOf("PageTitle").ShouldNotBeNullOrWhiteSpace();
        Settings().ShouldBe(before);
    }

    /// <summary>Empty while nothing was saved: the app keeps the defaults in memory.</summary>
    private static string Settings() => File.Exists(AppFixture.SettingsPath) ? File.ReadAllText(AppFixture.SettingsPath) : string.Empty;

    private static AutomationElement In(Window window, string automationId) =>
        window.FindFirstDescendant(cf => cf.ByAutomationId(automationId))
        ?? throw new InvalidOperationException($"No element with the id '{automationId}' in the window.");
}
