namespace GameStreamingHelper.Application.Updates;

/// <summary>Runs something that uses the internet and stops it when a stream begins: the stream comes first (P1,
/// docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3).</summary>
internal static class StreamStop
{
    /// <summary>How often the stream is looked at meanwhile.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>True when the work ended by itself, false when a stream stopped it. What goes wrong in the work, and the app closing, come as
    /// exceptions.</summary>
    public static async Task<bool> RunAsync(
        Func<CancellationToken, Task> work, Func<bool> streamOn, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        bool streamCame = false;
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task watching = WatchAsync();
        try
        {
            await work(stopping.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception) when (streamCame && !cancellationToken.IsCancellationRequested)
        {
            // Of any kind: work cut in the middle ends in its own way, and the caller hears that a stream stopped it.
            return false;
        }
        finally
        {
            await stopping.CancelAsync().ConfigureAwait(false);
            await watching.ConfigureAwait(false);
        }

        async Task WatchAsync()
        {
            try
            {
                while (true)
                {
                    await Task.Delay(CheckInterval, timeProvider, stopping.Token).ConfigureAwait(false);
                    if (streamOn())
                    {
                        streamCame = true;
                        await stopping.CancelAsync().ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // The work ended, or was just stopped above.
            }
        }
    }
}
