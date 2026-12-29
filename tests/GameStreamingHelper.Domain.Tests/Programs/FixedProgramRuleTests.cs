using GameStreamingHelper.Domain.Programs;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Programs;

/// <summary>What the app does with each program Sunshine runs from the fixed folder (ADR 0028, section 2).</summary>
public class FixedProgramRuleTests
{
    [Theory]
    [InlineData(null, null, null, FixedProgramStep.Leave)] // a development build: the program did not come along
    [InlineData(null, "old", "old", FixedProgramStep.Leave)]
    [InlineData("new", "new", null, FixedProgramStep.Leave)]
    [InlineData("new", "new", "new", FixedProgramStep.Leave)]
    [InlineData("new", null, null, FixedProgramStep.Put)]
    [InlineData("new", "old", "old", FixedProgramStep.Put)]
    [InlineData("new", "changed by someone", "new", FixedProgramStep.Put)]
    [InlineData("new", null, "old", FixedProgramStep.Put)] // another version is another file: the antivirus has not judged it
    [InlineData("new", null, "new", FixedProgramStep.StayGone)] // it was there and someone took it away
    public void Cada_situacao_tem_um_passo(string? bundled, string? inPlace, string? lastPut, FixedProgramStep expected) =>
        FixedProgramRule.Next(bundled, inPlace, lastPut).ShouldBe(expected);

    [Fact]
    public void So_o_trigger_e_o_porteiro_ficam_na_pasta_fixa() =>
        FixedProgramRule.Files.ShouldBe(["GameStreamingHelper.Trigger.exe", "GameStreamingHelper.LaunchWait.exe"]);
}
