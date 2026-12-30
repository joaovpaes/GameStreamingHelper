namespace GameStreamingHelper.Infrastructure.Startup;

/// <summary>
/// One program of ours telling another one something, by a named event of this Windows session. It carries no data, and costs nothing
/// while nobody says anything (P13). Also compiled into GameStreamingHelper.LaunchWait by link: only the framework.
/// </summary>
public static class NamedNotice
{
    /// <summary>False when nobody listens under this name.</summary>
    public static bool Signal(string name)
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(name, out EventWaitHandle? notice))
            {
                return false;
            }

            using (notice)
            {
                return notice.Set();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Calls <paramref name="heard"/>, on a thread of the pool, each time the notice comes, until it is disposed. Null when Windows
    /// refuses.</summary>
    public static IDisposable? Listen(string name, Action heard)
    {
        ArgumentNullException.ThrowIfNull(heard);

        try
        {
            return new Listener(new EventWaitHandle(false, EventResetMode.AutoReset, name), heard);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            return null;
        }
    }

    private sealed class Listener : IDisposable
    {
        private readonly EventWaitHandle _notice;
        private readonly RegisteredWaitHandle _wait;

        public Listener(EventWaitHandle notice, Action heard)
        {
            _notice = notice;
            _wait = ThreadPool.RegisterWaitForSingleObject(notice, (_, _) => heard(), null, Timeout.Infinite, executeOnlyOnce: false);
        }

        public void Dispose()
        {
            _wait.Unregister(null);
            _notice.Dispose();
        }
    }
}
