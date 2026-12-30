using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Setup;

/// <summary>E20: the conclusion of the assistant only tells of the rescue mode when Moonlight shows it.</summary>
public sealed class SetupRescueNameTests
{
    [Theory]
    [InlineData(false, SunshineParts.None, null, "Resgate")]
    [InlineData(true, SunshineParts.Rescue, SetupLineStatus.Done, "Resgate")]
    [InlineData(true, SunshineParts.App, SetupLineStatus.Done, null)]
    [InlineData(true, SunshineParts.Rescue, SetupLineStatus.Failed, null)]
    [InlineData(true, SunshineParts.Rescue, SetupLineStatus.Undone, null)]
    [InlineData(true, SunshineParts.Rescue, null, null)]
    public void So_diz_o_nome_do_que_ja_esta_no_Sunshine(bool isNew, SunshineParts chosen, SetupLineStatus? ended, string? expected)
    {
        var sunshine = new SunshineSetupState(
            SunshineStanding.ToChange, [], Apps: [new(SunshineCovers.OfPlaynite, "Playnite", IsNew: false), new(SunshineCovers.OfRescue, "Resgate", isNew)]);
        var state = new SetupState(
            Plan: new SetupPlan([], sunshine, []),
            Choice: new SetupChoice { Parts = chosen },
            Lines: ended is { } status ? [new SetupLine(SetupLine.Sunshine, status)] : null);

        state.RescueName.ShouldBe(expected);
    }

    [Fact]
    public void Sem_o_aplicativo_nao_ha_o_que_dizer()
    {
        new SetupState().RescueName.ShouldBeNull();
        new SetupState(Plan: new SetupPlan([], new SunshineSetupState(SunshineStanding.Ready, []), [])).RescueName.ShouldBeNull();
    }
}
