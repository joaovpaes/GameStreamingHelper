using GameStreamingHelper.Application.Diagnostics;

namespace GameStreamingHelper.Application.Programs;

/// <summary>
/// What the app still does when it is being uninstalled (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 4). The app that
/// was open has already been ended by force, maybe with a stream on, so the PC is put back from what is on the disk, like after a crash
/// (P2). The data and the fixed folder stay: Sunshine still finds its Trigger there. Whatever fails here, the uninstall goes on.
/// </summary>
/// <param name="putPcBack">Undoes what a stream left; true when all of it went back. Null when another copy of the app is open: the stream
/// is of that one.</param>
/// <param name="leaveStartup">Takes away the entry that starts this copy with Windows.</param>
/// <param name="log">The log.</param>
/// <param name="limit">How long to wait for <paramref name="putPcBack"/>; only a test changes it.</param>
public sealed class UninstallFarewell(Func<CancellationToken, Task<bool>>? putPcBack, Action leaveStartup, IDiagnosticLog log, TimeSpan? limit = null)
{
    /// <summary>Velopack documents 30 s for all of it, and then ends the program.</summary>
    public static readonly TimeSpan DefaultLimit = TimeSpan.FromSeconds(20);

    public async Task RunAsync()
    {
        await PutPcBackAsync().ConfigureAwait(false);

        try
        {
            leaveStartup();
        }
        catch (Exception ex)
        {
            Write(DiagnosticLevel.Warning, "the entry that starts the app with Windows stayed: " + ex.GetType().Name);
        }
    }

    private async Task PutPcBackAsync()
    {
        if (putPcBack is null)
        {
            Write(DiagnosticLevel.Info, "another copy of the app is open, and what is on the PC is left to it");
            return;
        }

        try
        {
            using var stopping = new CancellationTokenSource(limit ?? DefaultLimit);
            if (await putPcBack(stopping.Token).WaitAsync(stopping.Token).ConfigureAwait(false))
            {
                Write(DiagnosticLevel.Info, "nothing of a stream is left on the PC");
            }
            else
            {
                Write(DiagnosticLevel.Error, "something of a stream stayed on the PC");
            }
        }
        catch (Exception ex)
        {
            // Only the kind: a message can carry a folder of the person (P11).
            Write(DiagnosticLevel.Error, "the PC was not put back: " + ex.GetType().Name);
        }
    }

    private void Write(DiagnosticLevel level, string what) => log.Write(level, "app", DiagnosticEvents.Uninstalling, "uninstalling: " + what);
}
