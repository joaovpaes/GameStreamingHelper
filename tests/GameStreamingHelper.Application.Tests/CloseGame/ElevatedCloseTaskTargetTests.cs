using GameStreamingHelper.Application.CloseGame;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.CloseGame;

public sealed class ElevatedCloseTaskTargetTests
{
    private const string Installed = @"C:\Program Files\GameStreamingHelper\GameStreamingHelper.Elevated.exe";

    [Theory]
    [InlineData(Installed)]
    [InlineData("\"" + Installed + "\"")]
    [InlineData("  \"" + Installed + "\"  ")]
    [InlineData(@"c:\PROGRAM FILES\gamestreaminghelper\GameStreamingHelper.ELEVATED.exe")]
    public void A_copia_protegida_atual(string action)
    {
        Classify(action).ShouldBe(ElevatedCloseTaskTarget.Current);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\"\"")]
    [InlineData("GameStreamingHelper.Elevated.exe")]
    [InlineData(@"C:\Program Files\SunshineHelper\SunshineHelper.Elevated.exe")]
    [InlineData(@"C:\Program Files\SunshineHelper\SunshineHelper.Trigger.exe")]
    [InlineData(@"C:\Users\x\Downloads\GameStreamingHelper.Elevated.exe")]
    [InlineData(@"C:\Program Files\GameStreamingHelper\GameStreamingHelper.Elevated.exe.bak")]
    [InlineData("C:\\Program Files\\\0\\x.exe")]
    public void Qualquer_outra_coisa(string? action)
    {
        Classify(action).ShouldBe(ElevatedCloseTaskTarget.Other);
    }

    private static ElevatedCloseTaskTarget Classify(string? action) => ElevatedCloseTaskTargets.Classify(action, Installed);
}
