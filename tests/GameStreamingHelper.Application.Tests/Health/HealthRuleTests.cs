using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Monitoring;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Health;

/// <summary>E5b (ADR 0027, decision of E5): what each line of the Health screen says, and what its button does.</summary>
public sealed class HealthRuleTests
{
    private static readonly HealthFacts _allRight = new()
    {
        Sunshine = Installed(ComponentId.Sunshine) with { Publisher = "LizardByte" },
        ViGEmBus = Installed(ComponentId.ViGEmBus),
        Playnite = Installed(ComponentId.Playnite),
        Rtss = Installed(ComponentId.Rtss),
        IsSunshineRunning = true,
        SunshineSetup = Setup(),
        Log = new SunshineLogFacts(IsSet: true, IsThere: true, CanFind: true, LogLevelVerdict.Sufficient),
        Encoder = "amdvce",
        PlayniteNow = new PlayniteOwnFacts(IsSetUp: true, TakesController: true),
        Extension = PlayniteExtensionState.Installed,
        UsesFpsLimit = true,
        RtssNow = new RtssFacts(IsRunning: true, CanStart: false, CanWrite: true),
        Administrator = ElevatedCloseSetupState.Allowed,
        Gpus = [new GpuFacts("Card", null, null)],
        Monitors = [new MonitorFacts("Screen", true, 1920, 1080, 60, HdrSupported: true, HdrEnabled: false)],
        WindowsBuild = HealthRule.TestedWindowsBuild,
    };

    [Fact]
    public void Com_tudo_certo_ha_uma_linha_para_cada_assunto_e_nada_a_fazer()
    {
        var items = HealthRule.Evaluate(_allRight);

        items.Select(item => item.Subject).ShouldBe(Enum.GetValues<HealthSubject>());
        items.Where(item => item.Subject != HealthSubject.Hdr).ShouldAllBe(item => item.Level == HealthLevel.Ok);
        items.ShouldAllBe(item => item.Fix == HealthFix.None);
    }

    [Fact]
    public void Num_PC_limpo_so_aparece_o_que_ja_se_pode_resolver()
    {
        var items = HealthRule.Evaluate(new HealthFacts { IsSunshineRunning = false, WindowsBuild = HealthRule.TestedWindowsBuild });

        items.Where(item => item.Fix == HealthFix.InstallProgram).Select(item => item.Program)
            .ShouldBe([ComponentId.Sunshine, ComponentId.ViGEmBus, ComponentId.Playnite, ComponentId.Rtss]);
        items.Select(item => item.Subject).ShouldNotContain(HealthSubject.SunshineLog, "there is no Sunshine to have a log");
        items.Select(item => item.Subject).ShouldNotContain(HealthSubject.Extension, "there is no Playnite to have it");
        Of(items, HealthSubject.Rtss).Level.ShouldBe(HealthLevel.Info, "no profile limits the frames");
    }

    // Never a problem (P8): the PC may only have refused to answer.
    [Fact]
    public void O_que_nao_deu_para_ler_nunca_e_problema()
    {
        var items = HealthRule.Evaluate(new HealthFacts
        {
            Sunshine = _allRight.Sunshine,
            ViGEmBus = _allRight.ViGEmBus,
            Playnite = _allRight.Playnite,
            Rtss = _allRight.Rtss,
            UsesFpsLimit = true,
        });

        items.ShouldNotContain(item => item.Level == HealthLevel.Attention);
        items.Count(item => item.Level == HealthLevel.Unknown).ShouldBe(9);
    }

    [Theory]
    [InlineData("LizardByte", "2026.914.233613", true, HealthFinding.SunshineReady, HealthLevel.Ok, HealthFix.None)]
    [InlineData("SunshineStream", "2026.914.233613", null, HealthFinding.SunshineReady, HealthLevel.Ok, HealthFix.None)]
    [InlineData(null, "2026.914.233613", true, HealthFinding.SunshineReady, HealthLevel.Ok, HealthFix.None)]
    [InlineData("LizardByte", "2027.101.1", true, HealthFinding.SunshineNewer, HealthLevel.Info, HealthFix.None)]
    [InlineData("LizardByte", "2025.924.1", true, HealthFinding.SunshineOld, HealthLevel.Attention, HealthFix.InstallProgram)]
    [InlineData("LizardByte", "2026.914.233613", false, HealthFinding.SunshineClosed, HealthLevel.Attention, HealthFix.None)]
    [InlineData("Someone else", "2026.914.233613", true, HealthFinding.SunshineNotOfficial, HealthLevel.Attention, HealthFix.None)]
    [InlineData("LizardByte", "nightly", true, HealthFinding.SunshineNotOfficial, HealthLevel.Attention, HealthFix.None)]
    public void Sunshine(string? publisher, string version, bool? running, HealthFinding finding, HealthLevel level, HealthFix fix) =>
        Of(_allRight with { Sunshine = new InstalledComponent(version, Publisher: publisher), IsSunshineRunning = running }, HealthSubject.Sunshine)
            .ShouldSatisfyAllConditions(
                item => item.Finding.ShouldBe(finding), item => item.Level.ShouldBe(level), item => item.Fix.ShouldBe(fix));

    [Fact]
    public void Sunshine_que_o_app_nao_pode_trocar_ou_que_nao_foi_instalado_e_dito_como_e()
    {
        Of(_allRight with { Sunshine = new InstalledComponent("2025.924.1", CanUpdate: false) }, HealthSubject.Sunshine)
            .ShouldBe(new HealthItem(HealthSubject.Sunshine, HealthLevel.Attention, HealthFinding.SunshineOldByHand, Detail: "2025.924.1"));
        var portable = HealthRule.Evaluate(_allRight with { Sunshine = null, SunshineSetup = new SunshineSetupState(SunshineStanding.Missing, []) });
        Of(portable, HealthSubject.Sunshine).ShouldBe(new HealthItem(HealthSubject.Sunshine, HealthLevel.Unknown, HealthFinding.SunshineUnknown));
        Of(portable, HealthSubject.SunshineSettings).Finding.ShouldBe(HealthFinding.SettingsUnknown);
    }

    [Theory]
    [InlineData(false, false, true, HealthFinding.LogNotSet, HealthFix.UseSunshineLog)]
    [InlineData(false, false, false, HealthFinding.LogNotSet, HealthFix.None)]
    [InlineData(true, false, true, HealthFinding.LogGone, HealthFix.UseSunshineLog)]
    [InlineData(true, true, true, HealthFinding.LogReady, HealthFix.None)]
    public void Registro_do_Sunshine(bool isSet, bool isThere, bool canFind, HealthFinding finding, HealthFix fix)
    {
        var item = Of(_allRight with { Log = new SunshineLogFacts(isSet, isThere, canFind, LogLevelVerdict.Unknown) }, HealthSubject.SunshineLog);

        item.Finding.ShouldBe(finding);
        item.Fix.ShouldBe(fix);
    }

    // The option counts more than the lines: right after it is changed, the log still has the old ones.
    [Fact]
    public void Quem_diz_se_o_registro_basta_e_a_opcao_e_so_sem_ela_as_linhas()
    {
        var facts = _allRight with { Log = new SunshineLogFacts(true, true, true, LogLevelVerdict.Insufficient) };
        Of(facts, HealthSubject.SunshineLog).Level.ShouldBe(HealthLevel.Ok);
        Of(facts with { SunshineSetup = Setup(Option("min_log_level")) }, HealthSubject.SunshineLog)
            .ShouldBe(new HealthItem(HealthSubject.SunshineLog, HealthLevel.Attention, HealthFinding.LogShort, HealthFix.SetUpSunshine));

        facts = facts with { SunshineSetup = null };
        Of(facts, HealthSubject.SunshineLog).Finding.ShouldBe(HealthFinding.LogShort);
        Of(facts with { Log = facts.Log! with { Level = LogLevelVerdict.Sufficient } }, HealthSubject.SunshineLog).Finding.ShouldBe(HealthFinding.LogReady);
    }

    [Fact]
    public void Ajustes_do_Sunshine()
    {
        Settings(Setup(Option("dd_configuration_option"))).ShouldBe((HealthFinding.SettingsToChange, HealthFix.SetUpSunshine));
        Settings(Setup(new SunshineChange(SunshineChangeKind.Preparation, "P", null, "x"))).ShouldBe((HealthFinding.SettingsToChange, HealthFix.SetUpSunshine));
        Settings(Setup(Option("amd_max_au_size"))).ShouldBe((HealthFinding.SettingsReady, HealthFix.None), "a recommendation is not a problem");
        Settings(Setup() with { Note = SunshineNote.ProgramsNotThere }).ShouldBe((HealthFinding.SettingsWaiting, HealthFix.None));
        Settings(Setup() with { Note = SunshineNote.FolderName }).ShouldBe((HealthFinding.SettingsByHand, HealthFix.None));
        Settings(Setup() with { Standing = SunshineStanding.NotUnderstood }).ShouldBe((HealthFinding.SettingsUnknown, HealthFix.None));

        var gone = Of(_allRight with { IsTriggerGone = true, SunshineSetup = null }, HealthSubject.SunshineSettings);
        gone.ShouldBe(new HealthItem(HealthSubject.SunshineSettings, HealthLevel.Attention, HealthFinding.TriggerGone));

        static (HealthFinding, HealthFix) Settings(SunshineSetupState state)
        {
            var item = Of(_allRight with { SunshineSetup = state }, HealthSubject.SunshineSettings);
            return (item.Finding, item.Fix);
        }
    }

    [Fact]
    public void Controle_virtual()
    {
        Of(_allRight with { ViGEmBus = null }, HealthSubject.Controller)
            .ShouldBe(new HealthItem(HealthSubject.Controller, HealthLevel.Attention, HealthFinding.ControllerMissing, HealthFix.InstallProgram, ComponentId.ViGEmBus));
        Of(_allRight with { ViGEmBus = new InstalledComponent("1.21.442") }, HealthSubject.Controller)
            .ShouldBe(new HealthItem(HealthSubject.Controller, HealthLevel.Attention, HealthFinding.ControllerOld, HealthFix.InstallProgram, ComponentId.ViGEmBus, "1.21.442"));
        Of(_allRight with { ViGEmBus = new InstalledComponent(null) }, HealthSubject.Controller).Level.ShouldBe(HealthLevel.Ok, "the driver is there");
        Of(_allRight with { HasOldViGEmBusUpdater = true }, HealthSubject.Controller)
            .ShouldBe(new HealthItem(HealthSubject.Controller, HealthLevel.Attention, HealthFinding.ControllerOldUpdater));
        Of(_allRight with { SunshineSetup = Setup(Option("gamepad")) }, HealthSubject.Controller)
            .ShouldBe(new HealthItem(HealthSubject.Controller, HealthLevel.Attention, HealthFinding.ControllerToChange, HealthFix.SetUpSunshine));
        Of(_allRight with { SunshineSetup = null }, HealthSubject.Controller).Finding.ShouldBe(HealthFinding.ControllerUnknown);
        Of(_allRight with { Sunshine = null, IsSunshineRunning = false, SunshineSetup = null }, HealthSubject.Controller)
            .Finding.ShouldBe(HealthFinding.ControllerReady, "without Sunshine there is nothing else to look at");
    }

    [Fact]
    public void Playnite_no_Sunshine()
    {
        Apps(Setup() with { OpensPlaynite = false, Standing = SunshineStanding.ToChange }).ShouldBe((HealthFinding.AppsMissing, HealthFix.OpenSunshinePage));
        Apps(Setup() with { OpensPlaynite = false, Note = SunshineNote.AppsElsewhere }).ShouldBe((HealthFinding.AppsUnknown, HealthFix.None));
        Apps(Setup() with { OpensPlaynite = false, Note = SunshineNote.ProgramsNotThere })
            .ShouldBe((HealthFinding.AppsUnknown, HealthFix.None), "the line above says that the app is still getting ready");

        // E22: what the app can do by itself.
        var made = new SunshineChange(SunshineChangeKind.Application, "Playnite", null, "gate");
        Apps(Setup(made) with { OpensPlaynite = false }).ShouldBe((HealthFinding.AppsToMake, HealthFix.SetUpSunshine));
        var direct = new SunshineChange(SunshineChangeKind.Command, "Games", @"C:\Playnite\Playnite.FullscreenApp.exe", "gate");
        Apps(Setup(direct)).ShouldBe((HealthFinding.AppsWithoutGate, HealthFix.SetUpSunshine));
        Of(_allRight with { SunshineSetup = Setup(direct) }, HealthSubject.SunshineSettings).Level.ShouldBe(HealthLevel.Ok, "said only once");

        // E13: a stream does not need it.
        var rescue = new SunshineChange(SunshineChangeKind.Application, SunshineSetup.RescueApp, null, "gate");
        Apps(Setup(rescue)).ShouldBe((HealthFinding.AppsWithoutRescue, HealthFix.SetUpSunshine));
        Of(_allRight with { SunshineSetup = Setup(rescue) }, HealthSubject.SunshineApps).Level.ShouldBe(HealthLevel.Info);
        Apps(Setup(rescue, made) with { OpensPlaynite = false }).ShouldBe((HealthFinding.AppsToMake, HealthFix.SetUpSunshine), "what matters most");

        static (HealthFinding, HealthFix) Apps(SunshineSetupState state)
        {
            var item = Of(_allRight with { SunshineSetup = state }, HealthSubject.SunshineApps);
            return (item.Finding, item.Fix);
        }
    }

    [Fact]
    public void Sem_o_Playnite_so_a_linha_dele_diz_que_falta_abri_lo()
    {
        var items = HealthRule.Evaluate(_allRight with { Playnite = null, SunshineSetup = Setup() with { OpensPlaynite = false, Note = SunshineNote.NoPlaynite } });

        items.Select(item => item.Subject).ShouldNotContain(HealthSubject.SunshineApps);
        Of(items, HealthSubject.Playnite).Finding.ShouldBe(HealthFinding.PlayniteMissing);
    }

    // E22. What could not be read is not a problem.
    [Theory]
    [InlineData(false, null, HealthFinding.PlayniteNotSetUp)]
    [InlineData(false, false, HealthFinding.PlayniteNotSetUp)]
    [InlineData(true, false, HealthFinding.PlayniteIgnoresController)]
    [InlineData(null, false, HealthFinding.PlayniteIgnoresController)]
    [InlineData(null, null, null)]
    [InlineData(true, null, null)]
    public void O_que_falta_dentro_do_Playnite_e_com_a_pessoa(bool? isSetUp, bool? takesController, HealthFinding? finding)
    {
        var facts = _allRight with { PlayniteNow = new PlayniteOwnFacts(isSetUp, takesController) };

        Of(facts, HealthSubject.Playnite).ShouldBe(finding is { } found
            ? new HealthItem(HealthSubject.Playnite, HealthLevel.Attention, found, HealthFix.OpenPlaynite)
            : new HealthItem(HealthSubject.Playnite, HealthLevel.Ok, HealthFinding.PlayniteReady, Detail: ApprovedComponents.Playnite.Version));
    }

    [Theory]
    [InlineData(PlayniteExtensionState.NotInstalled, HealthFinding.ExtensionMissing, HealthFix.InstallExtension)]
    [InlineData(PlayniteExtensionState.Outdated, HealthFinding.ExtensionOld, HealthFix.InstallExtension)]
    [InlineData(PlayniteExtensionState.FolderNotSet, HealthFinding.ExtensionNoFolder, HealthFix.None)]
    [InlineData(PlayniteExtensionState.FolderInvalid, HealthFinding.ExtensionNoFolder, HealthFix.None)]
    [InlineData(PlayniteExtensionState.NotOurs, HealthFinding.ExtensionUnknown, HealthFix.None)]
    [InlineData(PlayniteExtensionState.SourceMissing, HealthFinding.ExtensionUnknown, HealthFix.None)]
    public void Extensao_do_Playnite(PlayniteExtensionState state, HealthFinding finding, HealthFix fix)
    {
        var item = Of(_allRight with { Extension = state }, HealthSubject.Extension);

        item.Finding.ShouldBe(finding);
        item.Fix.ShouldBe(fix);
    }

    // The app works without them, so a newer version is only an offer.
    [Fact]
    public void Playnite_ou_RTSS_antigo_nao_pede_atencao()
    {
        Of(_allRight with { Playnite = new InstalledComponent("10.1") }, HealthSubject.Playnite)
            .ShouldBe(new HealthItem(HealthSubject.Playnite, HealthLevel.Info, HealthFinding.PlayniteOld, HealthFix.InstallProgram, ComponentId.Playnite, "10.1"));
        Of(_allRight with { Rtss = new InstalledComponent("7.3.6") }, HealthSubject.Rtss)
            .ShouldBe(new HealthItem(HealthSubject.Rtss, HealthLevel.Info, HealthFinding.RtssOld, HealthFix.InstallProgram, ComponentId.Rtss, "7.3.6"));
    }

    [Theory]
    [InlineData(false, true, true, HealthFinding.RtssClosed, HealthFix.StartRtss)]
    [InlineData(false, false, true, HealthFinding.RtssClosed, HealthFix.None)]
    [InlineData(true, false, false, HealthFinding.RtssNotAllowed, HealthFix.AllowRtss)]
    [InlineData(true, false, null, HealthFinding.RtssReady, HealthFix.None)]
    public void RTSS_so_importa_com_limite_de_quadros_em_algum_perfil(bool running, bool canStart, bool? canWrite, HealthFinding finding, HealthFix fix)
    {
        var facts = _allRight with { RtssNow = new RtssFacts(running, canStart, canWrite) };

        var item = Of(facts, HealthSubject.Rtss);
        item.Finding.ShouldBe(finding);
        item.Fix.ShouldBe(fix);
        Of(facts with { UsesFpsLimit = false }, HealthSubject.Rtss).Level.ShouldBe(HealthLevel.Ok);
    }

    [Fact]
    public void Sem_o_RTSS_so_ha_problema_se_algum_perfil_limita_os_quadros()
    {
        Of(_allRight with { Rtss = null }, HealthSubject.Rtss)
            .ShouldBe(new HealthItem(HealthSubject.Rtss, HealthLevel.Attention, HealthFinding.RtssMissing, HealthFix.InstallProgram, ComponentId.Rtss));
        Of(_allRight with { Rtss = null, UsesFpsLimit = false }, HealthSubject.Rtss)
            .ShouldBe(new HealthItem(HealthSubject.Rtss, HealthLevel.Info, HealthFinding.RtssOptional, HealthFix.InstallProgram, ComponentId.Rtss));
    }

    [Theory]
    [InlineData(ElevatedCloseSetupState.NotAllowed, HealthLevel.Info, HealthFinding.AdministratorOptional, HealthFix.AllowAdministrator)]
    [InlineData(ElevatedCloseSetupState.Outdated, HealthLevel.Attention, HealthFinding.AdministratorBroken, HealthFix.AllowAdministrator)]
    [InlineData(ElevatedCloseSetupState.NeedsReinstall, HealthLevel.Attention, HealthFinding.AdministratorBroken, HealthFix.AllowAdministrator)]
    [InlineData(ElevatedCloseSetupState.Removed, HealthLevel.Attention, HealthFinding.AdministratorBroken, HealthFix.AllowAdministrator)]
    [InlineData(ElevatedCloseSetupState.AuxiliaryMissing, HealthLevel.Attention, HealthFinding.AdministratorAuxiliaryGone, HealthFix.None)]
    [InlineData(ElevatedCloseSetupState.NotAdminAccount, HealthLevel.Info, HealthFinding.AdministratorOtherAccount, HealthFix.None)]
    public void Permissao_de_administrador_e_escolha_da_pessoa(ElevatedCloseSetupState state, HealthLevel level, HealthFinding finding, HealthFix fix) =>
        Of(_allRight with { Administrator = state }, HealthSubject.Administrator).ShouldBe(new HealthItem(HealthSubject.Administrator, level, finding, fix));

    [Fact]
    public void Placa_de_video()
    {
        Of(_allRight with { Encoder = "software" }, HealthSubject.Video)
            .ShouldBe(new HealthItem(HealthSubject.Video, HealthLevel.Attention, HealthFinding.VideoSoftware));
        Of(_allRight with { Gpus = [new GpuFacts("A", null, null), new GpuFacts("B", null, null), new GpuFacts("A", "1", null)] }, HealthSubject.Video)
            .Detail.ShouldBe("A + B");
    }

    [Theory]
    [InlineData(true, true, HealthFinding.HdrOn, HealthLevel.Info)]
    [InlineData(true, false, HealthFinding.HdrOff, HealthLevel.Info)]
    [InlineData(false, false, HealthFinding.HdrNone, HealthLevel.Info)]
    [InlineData(null, null, HealthFinding.HdrUnknown, HealthLevel.Unknown)]
    public void HDR_e_so_informacao(bool? supported, bool? enabled, HealthFinding finding, HealthLevel level) =>
        Of(_allRight with { Monitors = [new MonitorFacts("Screen", true, 1920, 1080, 60, supported, enabled)] }, HealthSubject.Hdr)
            .ShouldBe(new HealthItem(HealthSubject.Hdr, level, finding));

    [Theory]
    [InlineData(19045, HealthFinding.WindowsOld)]
    [InlineData(HealthRule.TestedWindowsBuild - 1, HealthFinding.WindowsOld)]
    [InlineData(HealthRule.TestedWindowsBuild + 1, HealthFinding.WindowsReady)]
    public void Windows_mais_antigo_que_o_testado_fica_fora_do_ambiente(int build, HealthFinding finding) =>
        Of(_allRight with { WindowsBuild = build }, HealthSubject.Windows).Finding.ShouldBe(finding);

    [Fact]
    public void O_pacote_leva_uma_linha_so_com_o_que_nao_esta_certo()
    {
        HealthSource.Describe(HealthRule.Evaluate(_allRight)).ShouldBe("health: 11 of 12 ok · HdrOff (Info)");
        HealthSource.Describe(HealthRule.Evaluate(_allRight with { Playnite = null, Administrator = null }))
            .ShouldBe("health: 8 of 11 ok · PlayniteMissing (Attention) · AdministratorUnknown (Unknown) · HdrOff (Info)");
        HealthSource.Describe([]).ShouldBe("health: 0 of 0 ok");
    }

    private static InstalledComponent Installed(ComponentId id) => new(ApprovedComponents.Of(id).Version);

    private static SunshineSetupState Setup(params SunshineChange[] changes) =>
        new(changes.Length == 0 ? SunshineStanding.Ready : SunshineStanding.ToChange, changes, OpensPlaynite: true);

    private static SunshineChange Option(string name) => new(SunshineChangeKind.Option, name, null, "x");

    private static HealthItem Of(HealthFacts facts, HealthSubject subject) => Of(HealthRule.Evaluate(facts), subject);

    private static HealthItem Of(IReadOnlyList<HealthItem> items, HealthSubject subject) => items.Single(item => item.Subject == subject);
}
