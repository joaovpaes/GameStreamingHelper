using GameStreamingHelper.Application.Overlay;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Overlay;

/// <summary>What the log says of RTSS and the game (D-TELEMETRIA-SOME-TROCA-JOGO).</summary>
public sealed class RtssGameViewTests
{
    [Fact]
    public void Each_case_has_its_own_words()
    {
        new RtssGameView(false).Describe().ShouldBe("RTSS is not in the game");
        new RtssGameView(true).Describe().ShouldBe("RTSS is in the game, but has not seen it draw");
        new RtssGameView(true, 8).Describe().ShouldBe("RTSS is in the game (Direct3D 12), with no frame measured");
        new RtssGameView(true, 10, 59.94, TimeSpan.FromMilliseconds(1234)).Describe()
            .ShouldBe("RTSS is in the game (Vulkan), 60 FPS measured 1234 ms ago");
        new RtssGameView(true, 77).Describe().ShouldBe("RTSS is in the game (API 77), with no frame measured");
    }
}
