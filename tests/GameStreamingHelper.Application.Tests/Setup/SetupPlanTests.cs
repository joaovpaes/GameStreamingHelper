using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Setup;

/// <summary>E5d (ADR 0027, decision of E5): what the assistant proposes, and what the person can leave out.</summary>
public sealed class SetupPlanTests
{
    private static readonly SunshineChange _screen = new(SunshineChangeKind.Option, "dd_configuration_option", "ensure_active", "disabled");
    private static readonly SunshineChange _log = new(SunshineChangeKind.Option, "min_log_level", null, "1");
    private static readonly SunshineSetupState _ready = new(SunshineStanding.Ready, []);
    private static readonly SunshineSetupState _toChange = new(SunshineStanding.ToChange, [_screen, _log]);
    private static readonly HealthItem _extensionReady = new(HealthSubject.Extension, HealthLevel.Ok, HealthFinding.ExtensionReady);

    [Fact]
    public void Num_PC_pronto_nada_e_proposto()
    {
        var plan = SetupPlan.For(Programs(), [_extensionReady], _ready, startsWithWindows: true);

        plan.Pieces.Select(piece => piece.Id).ShouldBe([.. SetupPlan.EachPiece]);
        plan.Pieces.ShouldAllBe(piece => piece.IsThere && !piece.IsLocked);
        var work = plan.Of(new SetupChoice());
        work.Count.ShouldBe(0);
        work.NeedsAdministrator.ShouldBeFalse();
    }

    [Fact]
    public void Num_PC_limpo_tudo_e_proposto_e_so_o_RTSS_pode_ficar_de_fora()
    {
        var plan = SetupPlan.For(
            Programs(ComponentStanding.Missing, ComponentStanding.Missing, ComponentStanding.Missing, ComponentStanding.Missing),
            [],
            new SunshineSetupState(SunshineStanding.ToChange, [_log]),
            startsWithWindows: false);

        plan.Pieces.ShouldAllBe(piece => piece.Work == SetupPieceWork.Install && !piece.IsThere);
        plan.Settings.ShouldBe([SetupSettings.SunshineLog, SetupSettings.StartWithWindows]);
        plan.Of(new SetupChoice()).Count.ShouldBe(5 + 1 + 2);

        var least = plan.Of(new SetupChoice(SetupPieces.None, SunshineParts.None, SetupSettings.None));
        least.Pieces.Select(piece => piece.Id).ShouldBe([SetupPieces.Playnite, SetupPieces.Sunshine, SetupPieces.ViGEmBus, SetupPieces.Extension]);
        least.Count.ShouldBe(4);
    }

    [Fact]
    public void Uma_atualizacao_sempre_pode_esperar()
    {
        var plan = SetupPlan.For(
            Programs(sunshine: ComponentStanding.Old), [new(HealthSubject.Extension, HealthLevel.Attention, HealthFinding.ExtensionOld)], _ready, true);

        plan.Of(new SetupChoice()).Pieces.Select(piece => (piece.Id, piece.Work))
            .ShouldBe([(SetupPieces.Sunshine, SetupPieceWork.Update), (SetupPieces.Extension, SetupPieceWork.Update)]);
        plan.Of(new SetupChoice(Pieces: SetupPieces.All & ~SetupPieces.Sunshine)).Pieces.ShouldHaveSingleItem().Id.ShouldBe(SetupPieces.Extension);
    }

    [Theory]
    [InlineData(ComponentStanding.ByHand)]
    [InlineData(ComponentStanding.Unreadable)]
    public void No_que_o_app_nao_instala_ele_nao_mexe(ComponentStanding standing)
    {
        var plan = SetupPlan.For(Programs(sunshine: standing), [_extensionReady], _ready, startsWithWindows: true);

        plan.Pieces.Single(piece => piece.Id == SetupPieces.Sunshine).ShouldSatisfyAllConditions(
            piece => piece.Work.ShouldBe(SetupPieceWork.None),
            piece => piece.IsThere.ShouldBeTrue());
        plan.Of(new SetupChoice()).Count.ShouldBe(0);
    }

    [Theory]
    [InlineData(HealthFinding.ExtensionMissing, SetupPieceWork.Install, false)]
    [InlineData(HealthFinding.ExtensionOld, SetupPieceWork.Update, true)]
    [InlineData(HealthFinding.ExtensionReady, SetupPieceWork.None, true)]
    [InlineData(HealthFinding.ExtensionNoFolder, SetupPieceWork.None, false)]
    [InlineData(HealthFinding.ExtensionUnknown, SetupPieceWork.None, false)]
    public void A_extensao_segue_o_que_foi_achado(HealthFinding found, SetupPieceWork work, bool isThere)
    {
        var plan = SetupPlan.For(Programs(), [new(HealthSubject.Extension, HealthLevel.Attention, found)], _ready, startsWithWindows: true);

        var piece = plan.Pieces.Single(piece => piece.Id == SetupPieces.Extension);
        (piece.Work, piece.IsThere, piece.Extension).ShouldBe((work, isThere, found));
    }

    [Fact]
    public void So_vai_o_que_foi_escolhido()
    {
        var plan = SetupPlan.For(Programs(rtss: ComponentStanding.Missing), [_extensionReady], _toChange, startsWithWindows: false);

        var work = plan.Of(new SetupChoice(Pieces: SetupPieces.None, Parts: SunshineParts.All & ~SunshineParts.Screen, Settings: SetupSettings.None));

        work.Pieces.ShouldBeEmpty();
        work.Sunshine.ShouldBe([_log]);
        work.Parts.ShouldBe(SunshineParts.Log);
        work.Settings.ShouldBeEmpty();
        work.Count.ShouldBe(1);
    }

    // P4: the prompt is only announced when there will be one.
    [Theory]
    [InlineData(ComponentStanding.Missing, ComponentStanding.Ready, false)]
    [InlineData(ComponentStanding.Ready, ComponentStanding.Missing, true)]
    public void O_administrador_so_e_pedido_quando_precisa(ComponentStanding playnite, ComponentStanding sunshine, bool asks)
    {
        var plan = SetupPlan.For(Programs(playnite, sunshine), [_extensionReady], _ready, startsWithWindows: false);

        plan.Of(new SetupChoice()).NeedsAdministrator.ShouldBe(asks);
        SetupPlan.For(Programs(), [], _toChange, true).Of(new SetupChoice()).NeedsAdministrator.ShouldBeTrue("Sunshine changes");
    }

    [Fact]
    public void O_registro_do_Sunshine_so_e_proposto_quando_o_app_sabe_onde_ele_esta()
    {
        Settings(new HealthItem(HealthSubject.SunshineLog, HealthLevel.Attention, HealthFinding.LogNotSet, HealthFix.UseSunshineLog))
            .ShouldBe([SetupSettings.SunshineLog]);
        Settings(new HealthItem(HealthSubject.SunshineLog, HealthLevel.Attention, HealthFinding.LogNotSet)).ShouldBeEmpty();

        static IReadOnlyList<SetupSettings> Settings(HealthItem item) => SetupPlan.For(Programs(), [_extensionReady, item], _ready, startsWithWindows: null).Settings;
    }

    private static ComponentState[] Programs(
        ComponentStanding playnite = ComponentStanding.Ready,
        ComponentStanding sunshine = ComponentStanding.Ready,
        ComponentStanding viGEmBus = ComponentStanding.Ready,
        ComponentStanding rtss = ComponentStanding.Ready) =>
    [
        new(ComponentId.Playnite, playnite, null),
        new(ComponentId.Sunshine, sunshine, null),
        new(ComponentId.ViGEmBus, viGEmBus, null),
        new(ComponentId.Rtss, rtss, null),
    ];
}
