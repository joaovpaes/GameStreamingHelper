using System.Globalization;

namespace GameStreamingHelper.Application.Diagnostics;

/// <summary>
/// After a stream, gives back to Windows the memory the app no longer uses (E7f, docs/adr/0043-performance-como-requisito.md,
/// addendum 5). .NET only cleans up when it needs room, and an app that stands still never does: the pictures and the windows of the
/// stream stayed until the next one. Once per stream, never during one.
/// </summary>
/// <param name="read">The memory of this process.</param>
/// <param name="giveBack">The clean-up itself; every thread of the app stops for a few milliseconds.</param>
/// <param name="streamOn">Whether there is a stream, or something of one.</param>
/// <param name="time">The clock.</param>
/// <param name="log">Where the before and the after are written.</param>
public sealed class SpareMemory(Func<ProcessReading> read, Action giveBack, Func<bool> streamOn, TimeProvider time, IDiagnosticLog log) : IDisposable
{
    /// <summary>Time for the PC to be put back and the last windows to close.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private ITimer? _waiting;
    private bool _closed;

    public void StreamEnded()
    {
        lock (_gate)
        {
            _waiting?.Dispose();
            _waiting = _closed
                ? null
                : time.CreateTimer(_ => SafeFire.Run(GiveBack, log, CostSampler.Area, "give the spare memory back"), null, Wait, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
            _waiting?.Dispose();
            _waiting = null;
        }
    }

    private void GiveBack()
    {
        if (streamOn())
        {
            return;
        }

        double before = Megabytes(read());
        long started = time.GetTimestamp();
        giveBack();
        double took = time.GetElapsedTime(started).TotalMilliseconds;
        log.Write(
            DiagnosticLevel.Info,
            CostSampler.Area,
            DiagnosticEvents.SpareMemoryGivenBack,
            string.Create(CultureInfo.InvariantCulture, $"spare memory given back after the stream: mem-mb={before:F1} before, {Megabytes(read()):F1} after, in {took:F0} ms"));
    }

    private static double Megabytes(ProcessReading reading) => reading.WorkingSetBytes / 1048576.0;
}
