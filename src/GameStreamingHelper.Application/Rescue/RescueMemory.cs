using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Session;

namespace GameStreamingHelper.Application.Rescue;

/// <summary>What the app that was stuck had written down, read before the rescue mode undoes it and deletes the records.</summary>
/// <param name="StreamStart">When the stream left behind began; null when none was.</param>
/// <param name="FrozenGame">The game that was frozen; null when none was.</param>
public sealed record RescueMemory(DateTimeOffset? StreamStart, ProcessIdentity? FrozenGame)
{
    public static RescueMemory Nothing { get; } = new(null, null);

    /// <param name="session">The record of the stream.</param>
    /// <param name="frozen">The record of the frozen game.</param>
    /// <param name="cancellationToken">Stops reading.</param>
    public static async Task<RescueMemory> ReadAsync(ISessionSnapshotStore session, ISessionSnapshotStore frozen, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(frozen);
        var status = await new SessionStatusReader(session).ReadAsync(cancellationToken).ConfigureAwait(false);
        string? game = null;
        try
        {
            game = await frozen.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Whoever lets the game go reads it again, and says so in the log.
        }

        return new RescueMemory(status.Since, game is null ? null : PausedGameSerializer.TryDeserialize(game)?.ToIdentity());
    }
}
