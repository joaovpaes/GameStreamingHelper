using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Rescue;

/// <summary>What is read before the rescue mode deletes it (docs/adr/0027, decision of E13).</summary>
public sealed class RescueMemoryTests
{
    private static readonly DateTimeOffset _streamStart = new(2026, 12, 30, 20, 0, 0, TimeSpan.Zero);

    private readonly FakeSessionSnapshotStore _session = new();
    private readonly FakeSessionSnapshotStore _frozen = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task It_keeps_the_start_of_the_stream_and_the_frozen_game()
    {
        var game = new ProcessIdentity(200, "Charlie", _streamStart.AddMinutes(2));
        _session.Content = SessionSnapshotSerializer.Serialize(
            SessionSnapshot.Create("sessao-1", BootIdentity.Unknown, _streamStart, [], "tv-4k", "Sala").WithState(SessionState.Applied));
        _frozen.Content = PausedGameSerializer.Serialize(PausedGame.From(game, elevated: false, _streamStart.AddMinutes(9)));

        (await RescueMemory.ReadAsync(_session, _frozen, Token)).ShouldBe(new RescueMemory(_streamStart, game));
    }

    [Fact]
    public async Task With_nothing_written_down_there_is_nothing_to_keep() =>
        (await RescueMemory.ReadAsync(_session, _frozen, Token)).ShouldBe(RescueMemory.Nothing);

    [Fact]
    public async Task A_record_that_cannot_be_read_does_not_stop_the_rescue()
    {
        _session.Content = "not a snapshot";
        _frozen.Content = "not a game";

        (await RescueMemory.ReadAsync(_session, _frozen, Token)).ShouldBe(RescueMemory.Nothing);

        _session.ThrowOnRead = new IOException("in use");
        _frozen.ThrowOnRead = new UnauthorizedAccessException();

        (await RescueMemory.ReadAsync(_session, _frozen, Token)).ShouldBe(RescueMemory.Nothing);
    }
}
