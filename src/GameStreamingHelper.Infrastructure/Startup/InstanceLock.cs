namespace GameStreamingHelper.Infrastructure.Startup;

/// <summary>
/// Keeps a single copy of the app running, under every name it has had: the app with the old name and the one with the new name
/// would fight over the screen and over the session (docs/adr/0071-nome-game-streaming-helper.md, item 4). Taken and given back on
/// the same thread, as Windows asks.
/// </summary>
public sealed class InstanceLock : IDisposable
{
    private readonly List<Mutex> _held = [];

    private InstanceLock()
    {
    }

    /// <summary>Takes all the names or none.</summary>
    /// <param name="takenBy">The name another program already holds.</param>
    public static InstanceLock? TryTake(IEnumerable<string> names, out string? takenBy)
    {
        ArgumentNullException.ThrowIfNull(names);

        var taken = new InstanceLock();
        foreach (string name in names.Distinct(StringComparer.Ordinal))
        {
            var mutex = new Mutex(initiallyOwned: true, name, out bool createdNew);
            if (!createdNew)
            {
                mutex.Dispose();
                taken.Dispose();
                takenBy = name;
                return null;
            }

            taken._held.Add(mutex);
        }

        takenBy = null;
        return taken;
    }

    public void Dispose()
    {
        foreach (Mutex mutex in _held)
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
        }

        _held.Clear();
    }
}
