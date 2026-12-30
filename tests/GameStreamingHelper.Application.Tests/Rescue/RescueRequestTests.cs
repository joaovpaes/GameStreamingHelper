using GameStreamingHelper.Application.Rescue;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Rescue;

public sealed class RescueRequestTests
{
    [Theory]
    [InlineData(true, "--rescue")]
    [InlineData(true, "--minimized", "--RESCUE")]
    [InlineData(false, "--minimized")]
    [InlineData(false)]
    public void Only_its_own_word_asks_for_it(bool expected, params string[] args) => RescueRequest.IsRequested(args).ShouldBe(expected);

    [Theory]
    [InlineData(4242, "--rescue", "--gate", "4242")]
    [InlineData(4242, "--rescue", "--GATE", "4242")]
    [InlineData(null, "--rescue")]
    [InlineData(null, "--rescue", "--gate")]
    [InlineData(null, "--rescue", "--gate", "-5")]
    [InlineData(null, "--rescue", "--gate", "0")]
    [InlineData(null, "--rescue", "--gate", "soon")]
    public void The_gate_says_which_process_it_is(int? expected, params string[] args) => RescueRequest.GateOf(args).ShouldBe(expected);

    [Theory]
    [InlineData(true, "--rescue", "--from-playnite")]
    [InlineData(false, "--rescue", "--gate", "4242")]
    public void Only_the_menu_of_Playnite_keeps_it_open(bool expected, params string[] args) => RescueRequest.IsFromPlaynite(args).ShouldBe(expected);

    [Fact]
    public void It_has_a_screen_unless_told_otherwise()
    {
        RescueRequest.HasScreen(["--rescue"]).ShouldBeTrue();
        RescueRequest.HasScreen(["--rescue", "--no-screen"]).ShouldBeFalse();
    }
}
