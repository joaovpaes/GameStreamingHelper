using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Settings;

public class FeatureFlagsTests
{
    [Fact]
    public void Arquivo_sem_features_nao_liga_chave_desconhecida()
    {
        var settings = SettingsSerializer.Deserialize(SettingsSerializer.ParseRaw("""{ "schemaVersion": 3 }"""));

        settings.Features.IsEnabled("qualquer").ShouldBeFalse();
        SettingsValidator.Validate(settings).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Chave_desconhecida_ou_ausente_conta_como_desligada()
    {
        var features = new FeatureSettings().With("a", true);

        features.IsEnabled("a").ShouldBeTrue();
        features.IsEnabled("b").ShouldBeFalse();
    }

    [Fact]
    public void Chave_ausente_vale_o_padrao_do_catalogo_e_o_valor_do_arquivo_manda()
    {
        var empty = new FeatureSettings();

        foreach (var feature in FeatureCatalog.All)
        {
            empty.IsEnabled(feature.Key).ShouldBe(feature.OnByDefault);
            var off = empty.With(feature.Key, false);
            off.IsEnabled(feature.Key).ShouldBe(off.IsKeptOn(feature.Key), feature.Key);
        }

        // PV0 (decision of the author, 2026-12-21) and E57 (2027-01-01): every switch proven on a device comes on; "Mark
        // problem", a tool for tests, stays off.
        FeatureCatalog.All.Where(f => !f.OnByDefault).Select(f => f.Key).ShouldBe([FeatureCatalog.MarkProblemKey]);
    }

    // E57: who turned one off before the update keeps it off. The two cards only go with the assistant off too.
    [Theory]
    [InlineData(FeatureCatalog.FixedProgramFolderKey)]
    [InlineData(FeatureCatalog.AppUpdatesKey)]
    [InlineData(FeatureCatalog.SetupAssistantKey)]
    [InlineData(FeatureCatalog.RescueKey)]
    [InlineData(FeatureCatalog.OfferProfileKey)]
    [InlineData(FeatureCatalog.ComponentsKey, FeatureCatalog.SetupAssistantKey)]
    [InlineData(FeatureCatalog.SunshineSetupKey, FeatureCatalog.SetupAssistantKey)]
    public void Quem_desligou_antes_de_vir_ligado_continua_com_ele_desligado(params string[] turnedOff)
    {
        var features = turnedOff.Aggregate(new FeatureSettings(), (all, key) => all.With(key, false));

        var loaded = SettingsSerializer.Deserialize(SettingsSerializer.ParseRaw(SettingsSerializer.Serialize(AppSettings.CreateDefault() with { Features = features })));

        turnedOff.ShouldAllBe(key => !loaded.Features.IsEnabled(key));
    }

    // E5: the Health screen and the assistant lead to those two cards.
    [Fact]
    public void O_assistente_ligado_mantem_ligados_os_cartoes_a_que_leva()
    {
        var off = new FeatureSettings()
            .With(FeatureCatalog.SetupAssistantKey, false)
            .With(FeatureCatalog.ComponentsKey, false)
            .With(FeatureCatalog.AppUpdatesKey, false);
        off.IsKeptOn(FeatureCatalog.ComponentsKey).ShouldBeFalse();

        var on = off.With(FeatureCatalog.SetupAssistantKey, true);

        FeatureCatalog.All.Where(feature => on.IsKeptOn(feature.Key)).Select(feature => feature.Key)
            .ShouldBe([FeatureCatalog.ComponentsKey, FeatureCatalog.SunshineSetupKey]);
        on.IsEnabled(FeatureCatalog.ComponentsKey).ShouldBeTrue();
        on.IsEnabled(FeatureCatalog.SunshineSetupKey).ShouldBeTrue();
        on.IsEnabled(FeatureCatalog.AppUpdatesKey).ShouldBeFalse();
        on.With(FeatureCatalog.SetupAssistantKey, false).IsEnabled(FeatureCatalog.ComponentsKey).ShouldBeFalse("what the person chose comes back");
    }

    [Fact]
    public void Ida_e_volta_mantem_as_chaves_inclusive_as_que_esta_versao_nao_conhece()
    {
        var original = AppSettings.CreateDefault() with
        {
            Features = new FeatureSettings().With("conhecida", true).With("de-versao-futura", false),
        };

        var loaded = SettingsSerializer.Deserialize(SettingsSerializer.ParseRaw(SettingsSerializer.Serialize(original)));

        loaded.Features.IsEnabled("conhecida").ShouldBeTrue();
        loaded.Features.Flags.ShouldContainKeyAndValue("de-versao-futura", false);
    }

    // E56: what CE1 to CE5 brought is always on. A file from before may still carry the keys, off.
    [Theory]
    [InlineData("closeGame.endStuck")]
    [InlineData("transitions.curtainExit")]
    [InlineData("closeGame.endLeftovers")]
    [InlineData("overlay.endOpenedBefore")]
    [InlineData("overlay.desktopMode")]
    public void Chave_de_interruptor_removido_no_arquivo_nao_atrapalha(string key)
    {
        string file = SettingsSerializer.Serialize(AppSettings.CreateDefault() with { Features = new FeatureSettings().With(key, false) });

        var settings = SettingsSerializer.Deserialize(SettingsSerializer.ParseRaw(file));

        SettingsValidator.Validate(settings).IsValid.ShouldBeTrue();
        FeatureCatalog.All.ShouldNotContain(feature => feature.Key == key);
        FeatureCatalog.All.ShouldAllBe(feature => settings.Features.IsEnabled(feature.Key) == feature.OnByDefault);
    }

    [Fact]
    public void With_nao_altera_o_original_e_preserva_as_outras_chaves()
    {
        var before = new FeatureSettings().With("a", true);

        var after = before.With("b", true).With("a", false);

        before.IsEnabled("a").ShouldBeTrue();
        after.IsEnabled("a").ShouldBeFalse();
        after.IsEnabled("b").ShouldBeTrue();
    }

    [Fact]
    public void Ligar_e_desligar_vale_na_hora_sem_reiniciar()
    {
        var holder = new CurrentSettingsHolder(AppSettings.CreateDefault());
        var flags = new FeatureFlags(holder);
        flags.IsEnabled("x").ShouldBeFalse();

        holder.Publish(holder.Current with { Features = holder.Current.Features.With("x", true) });
        flags.IsEnabled("x").ShouldBeTrue();

        holder.Publish(holder.Current with { Features = holder.Current.Features.With("x", false) });
        flags.IsEnabled("x").ShouldBeFalse();
    }

    [Fact]
    public void Toda_chave_do_catalogo_e_unica_e_tem_linha_no_registro()
    {
        FeatureCatalog.All.Select(f => f.Key).Distinct().Count().ShouldBe(FeatureCatalog.All.Count);

        string registry = File.ReadAllText(Path.Combine(FindRepoRoot(), "docs", "interruptores.md"));
        foreach (var feature in FeatureCatalog.All)
        {
            registry.ShouldContain($"`{feature.Key}`");
        }
    }

    [Fact]
    public void Tela_Geral_separa_preferencias_teste_e_debug()
    {
        // PV0b (decision of the author, 2026-12-21): permanent preferences, the tools for tests, and the launch switches
        // still waiting for a device; a proven launch switch leaves the screen until PV13 removes it.
        FeatureCatalog.InGroup(FeatureGroup.Preference).Select(f => f.Key).ShouldBe(
        [
            FeatureCatalog.MutePlayniteDuringGameKey,
            FeatureCatalog.HideTaskbarKey,
            FeatureCatalog.SessionBackdropKey,
            FeatureCatalog.HideCursorKey,
        ], ignoreOrder: true);
        FeatureCatalog.InGroup(FeatureGroup.Stores).Select(f => f.Key).ShouldBe([FeatureCatalog.SilentLaunchersKey]);
        FeatureCatalog.InGroup(FeatureGroup.Debug).Select(f => f.Key).ShouldBe(
            [FeatureCatalog.MarkProblemKey, FeatureCatalog.EventIdsKey], ignoreOrder: true);
        FeatureCatalog.InGroup(FeatureGroup.Testing).Select(f => f.Key).ShouldBeEmpty();
        FeatureCatalog.InGroup(FeatureGroup.Proven).Select(f => f.Key).ShouldBe(
            [FeatureCatalog.FixedProgramFolderKey, FeatureCatalog.AppUpdatesKey, FeatureCatalog.ComponentsKey, FeatureCatalog.SunshineSetupKey, FeatureCatalog.SetupAssistantKey, FeatureCatalog.RescueKey, FeatureCatalog.OfferProfileKey]);
    }

    [Fact]
    public void Chave_em_teste_vem_desligada_e_chave_provada_vem_ligada()
    {
        FeatureCatalog.InGroup(FeatureGroup.Testing).ShouldAllBe(f => !f.OnByDefault);
        FeatureCatalog.InGroup(FeatureGroup.Proven).ShouldAllBe(f => f.OnByDefault);
        FeatureCatalog.InGroup(FeatureGroup.Preference).ShouldAllBe(f => f.OnByDefault);
    }

    [Fact]
    public void Preferencia_e_debug_sao_permanentes_no_registro_e_o_resto_e_de_lancamento()
    {
        string[] lines = File.ReadAllLines(Path.Combine(FindRepoRoot(), "docs", "interruptores.md"));
        foreach (var feature in FeatureCatalog.All)
        {
            string line = lines.Single(l => l.StartsWith($"| `{feature.Key}` |", StringComparison.Ordinal));
            string type = line.Split('|')[2].Trim();
            bool permanent = feature.Group is FeatureGroup.Preference or FeatureGroup.Stores or FeatureGroup.Debug;
            type.ShouldBe(permanent ? "permanente" : "lançamento", feature.Key);
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "docs")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
    }
}
