using System.Diagnostics;

namespace GameStreamingHelper.Infrastructure.Startup;

/// <summary>Waits for another process to end.</summary>
public static class ProcessEnd
{
    /// <param name="processId">Of a process that is known to be open, or to have just ended.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    public static async Task WaitAsync(int processId, CancellationToken cancellationToken)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // It has ended already.
        }
    }
}
