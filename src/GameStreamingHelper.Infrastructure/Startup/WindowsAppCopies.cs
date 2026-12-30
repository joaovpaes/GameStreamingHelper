using System.Diagnostics;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Domain;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Infrastructure.CloseGame;
using GameStreamingHelper.Infrastructure.Launcher;

namespace GameStreamingHelper.Infrastructure.Startup;

/// <inheritdoc cref="IAppCopies"/>
/// <param name="names">The names of the program; only the tests give others, so that they never reach the app of the person.</param>
/// <param name="openedBefore">When this copy opened; only the tests give another moment.</param>
public sealed class WindowsAppCopies(IReadOnlyCollection<string>? names = null, DateTimeOffset? openedBefore = null) : IAppCopies
{
    // The one of the old name too (ADR 0071): it would change the same screen.
    private static readonly string[] _ownNames = [ProductName.Id, ProductName.OldId];

    private readonly WindowsProcessController _processes = new();
    private readonly WindowsGameWindowController _windows = new();

    /// <summary>The notice each copy listens to, by its own number: two copies never answer for each other.</summary>
    public static string LeaveNoticeOf(int processId) => $@"Local\{ProductName.Id}.Leave.{processId}";

    /// <summary>This copy's side of <see cref="AskToLeave"/>. Null when Windows refuses: it is then ended, like a stuck one.</summary>
    public static IDisposable? ListenToLeave(Action leave) => NamedNotice.Listen(LeaveNoticeOf(Environment.ProcessId), leave);

    /// <remarks>Only the older ones: of two rescues opened at the same time, the last one stays, instead of each sending the other away.</remarks>
    public IReadOnlyList<ProcessIdentity> Others()
    {
        using var own = Process.GetCurrentProcess();
        var opened = openedBefore ?? own.StartTime;
        return
        [
            .. _processes.FindByNames(names ?? _ownNames)
                .Where(copy => copy.Id != own.Id && copy.StartedAt <= opened && IsInSession(copy, own.SessionId)),
        ];
    }

    public bool AskToLeave(ProcessIdentity copy)
    {
        ArgumentNullException.ThrowIfNull(copy);
        return NamedNotice.Signal(LeaveNoticeOf(copy.Id));
    }

    public Task<bool> WaitForExitAsync(ProcessIdentity copy, TimeSpan timeout, CancellationToken cancellationToken) =>
        _processes.WaitForExitAsync(copy, timeout, cancellationToken);

    public Task<bool> EndAsync(ProcessIdentity copy, CancellationToken cancellationToken) => _windows.KillProcessAsync(copy, cancellationToken);

    private static bool IsInSession(ProcessIdentity copy, int session)
    {
        using var live = WindowsProcessController.FindLive(copy);
        try
        {
            return live?.SessionId == session;
        }
        catch (InvalidOperationException)
        {
            // It ended just now.
            return false;
        }
    }
}
