using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Application.Tests.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Rescue;

/// <summary>E13 (decision in ADR 0027, item 5): the stream lasts as long as the rescue mode, and goes on only with Playnite.</summary>
public sealed class RescueGateTests
{
    private readonly FakeRescue _rescue = new();
    private readonly ListDiagnosticLog _log = new();

    [Theory]
    [InlineData(RescueOpening.Opened)]
    [InlineData(RescueOpening.OpenedInTheStream)]
    public async Task The_stream_ends_with_the_rescue_mode(RescueOpening opening)
    {
        _rescue.Opening = opening;

        (await RunAsync()).ShouldBeFalse();

        _rescue.Done.ShouldBe(["open", "wait"]);
        _log.Events.ShouldNotContain(DiagnosticEvents.RescueFailed);
    }

    // The profile comes first: Playnite would open with the screen of the PC.
    [Fact]
    public async Task When_the_person_asks_for_Playnite_the_app_hears_of_the_stream_first()
    {
        _rescue.ExitCode = RescueRequest.ExitOpenPlaynite;

        (await RunAsync()).ShouldBeTrue();

        _rescue.Done.ShouldBe(["open", "wait", "tell"]);
    }

    [Fact]
    public async Task Playnite_opens_even_when_the_app_could_not_be_told()
    {
        _rescue.ExitCode = RescueRequest.ExitOpenPlaynite;
        _rescue.Tells = false;

        (await RunAsync()).ShouldBeTrue();

        _log.Events.ShouldContain(DiagnosticEvents.RescueFailed);
    }

    [Theory]
    [InlineData(RescueOpening.AppNotFound)]
    [InlineData(RescueOpening.DidNotOpen)]
    public async Task With_no_rescue_mode_the_stream_ends_and_the_log_says_why(RescueOpening opening)
    {
        _rescue.Opening = opening;

        (await RunAsync()).ShouldBeFalse();

        _rescue.Done.ShouldBe(["open"]);
        _log.Lines(DiagnosticEvents.RescueFailed).ShouldHaveSingleItem().ShouldContain(opening.ToString());
    }

    private Task<bool> RunAsync() => new RescueGate(_rescue, _log).RunAsync(TestContext.Current.CancellationToken);

    private sealed class FakeRescue : IRescueProgram
    {
        public List<string> Done { get; } = [];

        public RescueOpening Opening { get; set; } = RescueOpening.Opened;

        public int ExitCode { get; set; }

        public bool Tells { get; set; } = true;

        public RescueOpening Open()
        {
            Done.Add("open");
            return Opening;
        }

        public Task<int> WaitAsync(CancellationToken cancellationToken)
        {
            Done.Add("wait");
            return Task.FromResult(ExitCode);
        }

        public Task<bool> TellStreamStartedAsync(CancellationToken cancellationToken)
        {
            Done.Add("tell");
            return Task.FromResult(Tells);
        }
    }
}
