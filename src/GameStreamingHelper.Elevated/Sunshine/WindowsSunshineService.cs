using System.Diagnostics;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Elevated.Sunshine;

/// <summary><see cref="ISunshineService"/> over the service manager of Windows. The exit codes of <c>sc.exe</c> are those of Windows itself,
/// the same in every language.</summary>
internal sealed class WindowsSunshineService : ISunshineService
{
    private const int AlreadyRunning = 1056;
    private const int WaitMs = 30_000;

    /// <summary>For one that took too long to stop: giving up on it would leave the person without Sunshine.</summary>
    private const int StoppingMs = 90_000;
    private const int StepMs = 250;

    /// <summary>How long Sunshine has to stay up to count as started: with something wrong it ends in the first moments, and its service opens
    /// another one.</summary>
    private const int StaysUpMs = 3_000;

    private static readonly string[] _stop = ["stop", SunshineSetupContract.ServiceName];
    private static readonly string[] _start = ["start", SunshineSetupContract.ServiceName];

    public bool IsStreamOn() => StreamGate.IsRunning();

    public bool? Stop()
    {
        // One that is starting takes no orders yet.
        _ = Until(() => State() != ServiceState.StartPending);
        if (State() == ServiceState.Stopped)
        {
            return false;
        }

        // One that is already stopping refuses to be asked again.
        if (SystemTool.Run("sc.exe", _stop) != 0 && State() is null or ServiceState.Running)
        {
            return null;
        }

        return Until(() => State() == ServiceState.Stopped) ? true : null;
    }

    public bool Start()
    {
        // One that is still stopping cannot start, and says it is running.
        if (!Until(() => State() is ServiceState.Stopped or ServiceState.Running, StoppingMs)
            || !Until(() => State() != ServiceState.Stopped || SystemTool.Run("sc.exe", _start) is 0 or AlreadyRunning))
        {
            return false;
        }

        // The service only opens Sunshine, a few seconds later, and opens it again whenever it ends.
        HashSet<int> up = [];
        if (!Until(() => State() == ServiceState.Running && (up = RunningSunshines()).Count > 0))
        {
            return false;
        }

        Thread.Sleep(StaysUpMs);
        return State() == ServiceState.Running && up.Overlaps(RunningSunshines());
    }

    private static ServiceState? State() => WindowsServiceState.Of(SunshineSetupContract.ServiceName);

    private static bool Until(Func<bool> happened, int waitMs = WaitMs)
    {
        long end = Environment.TickCount64 + waitMs;
        while (!happened())
        {
            if (Environment.TickCount64 >= end)
            {
                return false;
            }

            Thread.Sleep(StepMs);
        }

        return true;
    }

    private static HashSet<int> RunningSunshines()
    {
        HashSet<int> found = [];
        foreach (Process process in Process.GetProcessesByName(SunshineSetupContract.Program))
        {
            using (process)
            {
                found.Add(process.Id);
            }
        }

        return found;
    }
}
