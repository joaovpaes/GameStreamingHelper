using System.Text.Json;
using FlaUI.Core.AutomationElements;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.UiTests;

/// <summary>
/// E7 (M18): the screens that came with the assistant (E5), through the real window: its switch, Health and the first two steps, which
/// only read the PC. The runner has no Playnite and no Sunshine, so there is always something to tell. Nothing is ever applied here.
/// Same rule as <see cref="ScreenTests"/>: that a message appears and what lands in settings.json, never the wording.
/// </summary>
[Collection(AppDefinition.Name)]
public class SetupScreenTests(AppFixture app) : PicturedTest
{
    private const string Assistant = "app.setupAssistant";

    /// <summary>The assistant needs it, so it stays on with it.</summary>
    private const string Programs = "app.components";

    private static void RequireDesktop() =>
        Assert.SkipUnless(AppFixture.Enabled, "Mexe no settings.json de verdade; só roda onde " + AppFixture.EnableVariable + "=1.");

    [Fact]
    public void Interruptor_do_assistente_mostra_a_tela_Saude_e_desligado_a_esconde()
    {
        RequireDesktop();
        app.Open("NavGeneral");
        app.FindOrNull("NavHealth", seconds: 0).ShouldBeNull();
        Switch(Programs).IsEnabled.ShouldBeTrue();

        try
        {
            Turn(on: true);

            app.FindOrNull("NavHealth", seconds: 30).ShouldNotBeNull();
            Switch(Programs).IsEnabled.ShouldBeFalse("the assistant needs it");
            Switch(Programs).IsChecked.ShouldBe(true);

            // The PC is read off the window's thread; without Playnite, something needs the person.
            app.Open("NavHealth");
            app.FindOrNull("HealthCalloutTitle", seconds: 60).ShouldNotBeNull("without Playnite there is something to tell");
            app.TextOf("HealthCalloutTitle").ShouldNotBeNullOrWhiteSpace();
            app.TextOf("HealthCalloutText").ShouldNotBeNullOrWhiteSpace();
        }
        finally
        {
            Turn(on: false);
        }

        AppFixture.Until(() => app.FindOrNull("NavHealth", seconds: 0) is null).ShouldBeTrue();
        AppFixture.Until(() => Switch(Programs).IsEnabled).ShouldBeTrue();
    }

    [Fact]
    public void Assistente_olha_propoe_volta_e_fecha_sem_mudar_nada()
    {
        RequireDesktop();
        try
        {
            Turn(on: true);
            string before = File.ReadAllText(AppFixture.SettingsPath);
            app.FindOrNull("NavHealth", seconds: 30).ShouldNotBeNull();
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
            File.ReadAllText(AppFixture.SettingsPath).ShouldBe(before);
        }
        finally
        {
            Turn(on: false);
        }
    }

    private static AutomationElement In(Window window, string automationId) =>
        window.FindFirstDescendant(cf => cf.ByAutomationId(automationId))
        ?? throw new InvalidOperationException($"No element with the id '{automationId}' in the window.");

    private CheckBox Switch(string key) => app.Find("Feature." + key).AsCheckBox();

    private void Turn(bool on)
    {
        app.Open("NavGeneral");
        Switch(Assistant).IsChecked = on;
        AppFixture.WaitForSettings(text => IsOn(text) == on);
        IsOn(File.ReadAllText(AppFixture.SettingsPath)).ShouldBe(on);
    }

    private static bool IsOn(string settingsJson)
    {
        using var document = JsonDocument.Parse(settingsJson);
        return document.RootElement.TryGetProperty("features", out var features)
            && features.TryGetProperty("flags", out var flags)
            && flags.TryGetProperty(Assistant, out var flag)
            && flag.GetBoolean();
    }
}
