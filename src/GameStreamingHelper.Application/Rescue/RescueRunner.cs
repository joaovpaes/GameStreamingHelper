using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Application.Session;

namespace GameStreamingHelper.Application.Rescue;

/// <summary>What became of RTSS.</summary>
public enum RescueRtss
{
    Open,
    Opened,
    NotInstalled,

    /// <summary>It is closed, and Windows only opens it with the person there to allow it.</summary>
    Closed,
    DidNotOpen,
}

/// <summary>What the rescue mode does to the PC, each part by the piece of the app that already did it.</summary>
public interface IRescueWork
{
    /// <summary>From then on, until <see cref="OpenAppAsync"/>, no other copy of the app opens.</summary>
    Task<AppTakeoverResult> TakeOverAsync(CancellationToken cancellationToken);

    /// <summary>Lets the frozen game go and then puts back what a stream changed, as every start of the app does.</summary>
    Task PutPcBackAsync(IPcBackProgress progress, CancellationToken cancellationToken);

    Task<RescueRtss> OpenRtssAsync(CancellationToken cancellationToken);

    /// <summary>Opens the app in the tray and waits until it listens to Sunshine. False when it does not.</summary>
    Task<bool> OpenAppAsync(CancellationToken cancellationToken);
}

/// <summary>Told as each part of putting the PC back ends.</summary>
public interface IPcBackProgress
{
    void Resumed(ResumeResult result);

    void PutBack(SessionRestoreResult result);
}

/// <summary>
/// The rescue mode, without its screen (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E13): takes the place of the app,
/// lets go of what is frozen, puts the PC back, opens RTSS and opens the app again. A part that fails does not stop the others, except the
/// first: with the old app still there, two would change the PC at the same time.
/// </summary>
public sealed class RescueRunner(IRescueWork work, TimeProvider timeProvider, IDiagnosticLog log)
{
    internal const string Area = "rescue";

    /// <summary>For each part. A driver that does not answer must not keep the person in front of a screen that does not move.</summary>
    public static TimeSpan TaskTimeout { get; } = TimeSpan.FromSeconds(60);

    /// <param name="show">Told of each line that changes, on any thread. They begin as <see cref="RescueLine.All"/>.</param>
    /// <param name="cancellationToken">The program is closing.</param>
    /// <returns>Whether nothing failed.</returns>
    public async Task<bool> RunAsync(Action<RescueLine> show, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(show);
        var run = new Run(show, log);

        if (!await run.DoAsync(RescueTask.TakeOver, TakeOverAsync).ConfigureAwait(false))
        {
            run.Skip(RescueTask.Frozen, RescueTask.Pc, RescueTask.Rtss, RescueTask.App);
            return false;
        }

        var pc = await PutPcBackAsync(run, cancellationToken).ConfigureAwait(false);
        bool isRtssRight = await run.DoAsync(RescueTask.Rtss, OpenRtssAsync).ConfigureAwait(false);
        if (pc == PcBack.StillWorking)
        {
            // The app would do the same work at the same time. It opens when the rescue closes.
            run.Skip(RescueTask.App);
            return false;
        }

        bool isAppOpen = await run.DoAsync(RescueTask.App, OpenAppAsync).ConfigureAwait(false);
        return pc == PcBack.Done && isRtssRight && isAppOpen;

        async Task<RescueLine> TakeOverAsync()
        {
            var result = await Limited(work.TakeOverAsync(cancellationToken)).ConfigureAwait(false);
            return new RescueLine(
                RescueTask.TakeOver,
                result switch
                {
                    AppTakeoverResult.NotOpen => RescueStatus.NothingToDo,
                    AppTakeoverResult.StillOpen => RescueStatus.Failed,
                    _ => RescueStatus.Done,
                },
                result.ToString());
        }

        async Task<RescueLine> OpenRtssAsync()
        {
            var result = await Limited(work.OpenRtssAsync(cancellationToken)).ConfigureAwait(false);
            return new RescueLine(
                RescueTask.Rtss,
                result switch
                {
                    RescueRtss.Opened => RescueStatus.Done,
                    RescueRtss.DidNotOpen => RescueStatus.Failed,
                    _ => RescueStatus.NothingToDo,
                },
                result.ToString());
        }

        async Task<RescueLine> OpenAppAsync()
        {
            bool isOpen = await Limited(work.OpenAppAsync(cancellationToken)).ConfigureAwait(false);
            return new RescueLine(RescueTask.App, isOpen ? RescueStatus.Done : RescueStatus.Failed, isOpen ? "Open" : "DidNotOpen");
        }

        Task<T> Limited<T>(Task<T> part) => part.WaitAsync(TaskTimeout, timeProvider, cancellationToken);
    }

    /// <summary>Two lines, by one piece of work.</summary>
    private async Task<PcBack> PutPcBackAsync(Run run, CancellationToken cancellationToken)
    {
        var progress = new PcBackProgress(run);
        run.Show(new RescueLine(RescueTask.Frozen, RescueStatus.Working));
        try
        {
            await work.PutPcBackAsync(progress, cancellationToken).WaitAsync(TaskTimeout, timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            run.Fail(progress.Now, ex);
            if (progress.Now == RescueTask.Frozen)
            {
                run.Skip(RescueTask.Pc);
            }

            return ex is TimeoutException ? PcBack.StillWorking : PcBack.Failed;
        }

        return progress.AllRight ? PcBack.Done : PcBack.Failed;
    }

    private enum PcBack
    {
        Done,
        Failed,

        /// <summary>It took too long, and nothing can stop it.</summary>
        StillWorking,
    }

    private sealed class PcBackProgress(Run run) : IPcBackProgress
    {
        public RescueTask Now { get; private set; } = RescueTask.Frozen;

        public bool AllRight { get; private set; } = true;

        public void Resumed(ResumeResult result)
        {
            Tell(new RescueLine(
                RescueTask.Frozen,
                result switch
                {
                    ResumeResult.Resumed => RescueStatus.Done,
                    ResumeResult.Failed => RescueStatus.Failed,
                    _ => RescueStatus.NothingToDo,
                },
                result.ToString()));
            Now = RescueTask.Pc;
            run.Show(new RescueLine(RescueTask.Pc, RescueStatus.Working));
        }

        public void PutBack(SessionRestoreResult result) => Tell(new RescueLine(
            RescueTask.Pc,
            result.Status switch
            {
                RestoreStatus.NothingToDo => RescueStatus.NothingToDo,
                RestoreStatus.Failed => RescueStatus.Failed,
                _ => RescueStatus.Done,
            },
            result.Status.ToString(),
            result.Notices));

        private void Tell(RescueLine line)
        {
            AllRight &= line.Status != RescueStatus.Failed;
            run.Tell(line);
        }
    }

    /// <summary>One run of the mode: where its lines go.</summary>
    private sealed class Run(Action<RescueLine> show, IDiagnosticLog log)
    {
        public void Show(RescueLine line) => show(line);

        /// <summary>Does one line from the beginning to the end. True when it did not fail.</summary>
        public async Task<bool> DoAsync(RescueTask task, Func<Task<RescueLine>> part)
        {
            Show(new RescueLine(task, RescueStatus.Working));
            try
            {
                var line = await part().ConfigureAwait(false);
                Tell(line);
                return line.Status != RescueStatus.Failed;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Fail(task, ex);
                return false;
            }
        }

        public void Tell(RescueLine line)
        {
            bool failed = line.Status == RescueStatus.Failed;
            log.Write(
                failed ? DiagnosticLevel.Warning : DiagnosticLevel.Info,
                Area,
                failed ? DiagnosticEvents.RescueFailed : DiagnosticEvents.Rescue,
                $"{line.Task}: {line.Status} ({line.Note})");
            Show(line);
        }

        /// <summary>Of any kind: the rest still has to be done. No message: it can carry a folder of the person (P11).</summary>
        public void Fail(RescueTask task, Exception why) =>
            Tell(new RescueLine(task, RescueStatus.Failed, why is TimeoutException ? "Timeout" : "Error"));

        public void Skip(params ReadOnlySpan<RescueTask> tasks)
        {
            foreach (var task in tasks)
            {
                Show(new RescueLine(task, RescueStatus.Skipped));
            }
        }
    }
}
