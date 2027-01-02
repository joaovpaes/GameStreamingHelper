using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Session;

/// <summary>E55 (docs/adr/0024-rtss-unico-limitador-de-fps.md): which FPS limits fall evenly on the refreshes of the PC's screen.</summary>
public class FpsPaceRuleTests
{
    [Theory]
    [InlineData(60, new[] { 30, 60 })]
    [InlineData(75, new[] { 75 })]
    [InlineData(120, new[] { 30, 40, 60, 120 })]
    [InlineData(144, new[] { 36, 48, 72, 144 })]
    [InlineData(165, new[] { 33, 55, 165 })]
    [InlineData(180, new[] { 45, 60, 90, 180 })]
    [InlineData(240, new[] { 60, 80, 120, 240 })]
    public void Steady_limits_are_the_highest_four_that_divide_the_rate(int screenRate, int[] expected) =>
        FpsPaceRule.SteadyLimits(screenRate).ShouldBe(expected);

    [Theory]
    [InlineData(0)]
    [InlineData(24)]
    public void A_rate_too_low_to_say_anything_has_none(int screenRate) => FpsPaceRule.SteadyLimits(screenRate).ShouldBeEmpty();

    [Theory]
    [InlineData(59, 60)] // 59.94 Hz, which Windows cuts to 59
    [InlineData(119, 120)]
    [InlineData(143, 144)]
    [InlineData(164, 165)]
    [InlineData(239, 240)]
    [InlineData(60, 60)]
    [InlineData(144, 144)]
    [InlineData(180, 180)]
    public void A_rate_that_windows_cut_goes_back_to_the_real_one(int reported, int expected) =>
        FpsPaceRule.ScreenRate(reported).ShouldBe(expected);

    [Theory]
    [InlineData(0)]
    [InlineData(1)] // "the default of the hardware": not a rate
    public void A_rate_windows_does_not_tell_is_unknown(int reported) => FpsPaceRule.ScreenRate(reported).ShouldBeNull();

    [Theory]
    [InlineData(60, 180, FpsPace.Steady)] // the three of the test of 2027-01-01
    [InlineData(90, 180, FpsPace.Steady)]
    [InlineData(120, 180, FpsPace.MayStutter)]
    [InlineData(30, 180, FpsPace.Steady)] // divides, even when it is not one of the four
    [InlineData(90, 120, FpsPace.MayStutter)]
    [InlineData(60, 60, FpsPace.Steady)]
    [InlineData(120, 60, FpsPace.AboveScreen)]
    public void The_pace_of_a_limit(int limit, int screenRate, FpsPace expected) => FpsPaceRule.Of(limit, screenRate).ShouldBe(expected);
}
