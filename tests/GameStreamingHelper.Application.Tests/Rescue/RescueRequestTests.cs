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
}
