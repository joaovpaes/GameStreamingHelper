using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain.Session;

namespace GameStreamingHelper.Application.Rescue;

/// <summary>The copies of this app open in this Windows session, apart from the one that asks.</summary>
public interface IAppCopies
{
    IReadOnlyList<ProcessIdentity> Others();

    /// <summary>Asks a copy to leave, as its Exit in the tray does. False when it does not hear that: it is older than the rescue mode, or it
    /// stopped before it could listen.</summary>
    bool AskToLeave(ProcessIdentity copy);

    /// <summary>True once it is gone.</summary>
    Task<bool> WaitForExitAsync(ProcessIdentity copy, TimeSpan timeout, CancellationToken cancellationToken);

    /// <summary>Ends the copy alone, and never what it opened (a store, Playnite). True when it is gone.</summary>
    Task<bool> EndAsync(ProcessIdentity copy, CancellationToken cancellationToken);
}

public enum AppTakeoverResult
{
    NotOpen,

    /// <summary>It answered and left by itself.</summary>
    Left,

    /// <summary>It was stuck.</summary>
    Ended,

    /// <summary>It could not be ended either.</summary>
    StillOpen,
}

/// <summary>
/// Gets the app that is open out of the way, so that a new one can put the PC back (docs/adr/0027-instalacao-completa-e-smart-wizard.md,
/// decision of E13). A healthy one leaves when it is asked; only one that does not is ended. What it leaves behind is on the disk, as in
/// any crash (P2).
/// </summary>
public sealed class AppTakeover(IAppCopies copies, IDiagnosticLog log)
{
    /// <summary>More than a healthy app takes to let a frozen game go and close.</summary>
    public static TimeSpan LeaveTimeout { get; } = TimeSpan.FromSeconds(10);

    public async Task<AppTakeoverResult> RunAsync(CancellationToken cancellationToken)
    {
        var result = AppTakeoverResult.NotOpen;
        foreach (var copy in copies.Others())
        {
            var one = await RunAsync(copy, cancellationToken).ConfigureAwait(false);
            log.Write(
                one == AppTakeoverResult.StillOpen ? DiagnosticLevel.Error : DiagnosticLevel.Info,
                RescueRunner.Area,
                one == AppTakeoverResult.StillOpen ? DiagnosticEvents.RescueFailed : DiagnosticEvents.Rescue,
                $"the app that was open: {one}");
            result = one > result ? one : result;
        }

        return result;
    }

    private async Task<AppTakeoverResult> RunAsync(ProcessIdentity copy, CancellationToken cancellationToken)
    {
        if (copies.AskToLeave(copy) && await copies.WaitForExitAsync(copy, LeaveTimeout, cancellationToken).ConfigureAwait(false))
        {
            return AppTakeoverResult.Left;
        }

        return await copies.EndAsync(copy, cancellationToken).ConfigureAwait(false) ? AppTakeoverResult.Ended : AppTakeoverResult.StillOpen;
    }
}
