using GameStreamingHelper.Application.Diagnostics;

namespace GameStreamingHelper.Application.Updates;

/// <summary>
/// Looks for a new version, downloads it and installs it, each one only when asked and never with a stream on
/// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3). One thing at a time: what is asked meanwhile is ignored.
/// </summary>
/// <param name="updater">Who does it.</param>
/// <param name="streamOn">Whether there is a stream, or something of one: a session to undo, the gate running.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="log">The log.</param>
public sealed class AppUpdateService(IAppUpdater updater, Func<bool> streamOn, TimeProvider timeProvider, IDiagnosticLog log)
{
    /// <summary>How often the stream is looked at while something comes from the internet.</summary>
    public static readonly TimeSpan StreamCheckInterval = TimeSpan.FromSeconds(1);

    private const string Area = "app";

    private volatile AppUpdateState _state = new(AppUpdateStep.None);
    private int _busy;

    /// <summary>Raised on any thread, after <see cref="State"/> changed.</summary>
    public event Action? Changed;

    public AppUpdateState State => _state;

    public string CurrentVersion => updater.CurrentVersion;

    /// <summary>Something is being looked for, downloaded or installed.</summary>
    public bool IsBusy => Volatile.Read(ref _busy) != 0;

    public Task LookAsync(CancellationToken cancellationToken) =>
        RunAsync(AppUpdateStep.Looking, AppUpdateProblem.LookFailed, LookAtNewestAsync, cancellationToken);

    /// <summary>Brings the version found by the look.</summary>
    public Task DownloadAsync(CancellationToken cancellationToken) =>
        _state is { Step: AppUpdateStep.Available, Update: { } update }
            ? RunAsync(AppUpdateStep.Downloading, AppUpdateProblem.DownloadFailed, token => BringAsync(update, token), cancellationToken)
            : Task.CompletedTask;

    /// <summary>"Update now". True when the installer is waiting: the app has to close, and it opens again by itself.</summary>
    public bool Install()
    {
        var before = _state;
        if (before is not { Step: AppUpdateStep.Downloaded, Update: { } update } || Interlocked.Exchange(ref _busy, 1) != 0)
        {
            return false;
        }

        try
        {
            if (streamOn())
            {
                Refuse(before);
                return false;
            }

            updater.InstallOnceClosed(UpdateArguments.UpdatedFrom(updater.CurrentVersion));
            log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.AppUpdate, $"closing to update from {updater.CurrentVersion} to {update.Version}");
            Publish(new AppUpdateState(AppUpdateStep.Installing, update));
            return true;
        }
        catch (Exception ex)
        {
            Fail(before, AppUpdateProblem.NotInstalled, ex);
            return false;
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    /// <summary>The updater opened the app. True when it is in the new version; false when it is still in the one it was before.</summary>
    public bool ReopenedFrom(string version)
    {
        if (string.Equals(version, updater.CurrentVersion, StringComparison.Ordinal))
        {
            log.Write(DiagnosticLevel.Warning, Area, DiagnosticEvents.AppUpdateFailed, $"the update did not come in; still in {version}");
            Publish(_state with { Problem = AppUpdateProblem.NotInstalled });
            return false;
        }

        log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.AppUpdate, $"updated from {version} to {updater.CurrentVersion}");
        return true;
    }

    /// <summary>The stream that stopped something is over. True when there was one to forget.</summary>
    public bool ForgetStream()
    {
        if (_state.Problem != AppUpdateProblem.StreamOn || Interlocked.Exchange(ref _busy, 1) != 0)
        {
            return false;
        }

        try
        {
            Publish(_state with { Problem = AppUpdateProblem.None });
            return true;
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private async Task<AppUpdateState> LookAtNewestAsync(CancellationToken cancellationToken)
    {
        if (await updater.LookAsync(cancellationToken).ConfigureAwait(false) is not { } update)
        {
            return new AppUpdateState(AppUpdateStep.UpToDate);
        }

        log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.AppUpdate, $"version {update.Version} is out ({update.Bytes} bytes, already here: {update.Downloaded})");
        return new AppUpdateState(update.Downloaded ? AppUpdateStep.Downloaded : AppUpdateStep.Available, update);
    }

    private async Task<AppUpdateState> BringAsync(AppUpdate update, CancellationToken cancellationToken)
    {
        await updater.DownloadAsync(
            percent => Publish(new AppUpdateState(AppUpdateStep.Downloading, update, percent)),
            cancellationToken).ConfigureAwait(false);
        log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.AppUpdate, $"version {update.Version} downloaded");
        return new AppUpdateState(AppUpdateStep.Downloaded, update with { Downloaded = true });
    }

    private async Task RunAsync(
        AppUpdateStep step,
        AppUpdateProblem ifItFails,
        Func<CancellationToken, Task<AppUpdateState>> work,
        CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            return;
        }

        var before = _state with { Problem = AppUpdateProblem.None };
        bool streamCame = false;
        try
        {
            if (streamOn())
            {
                Refuse(before);
                return;
            }

            Publish(new AppUpdateState(step, before.Update));
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            Task watching = StopWhenStreamComesAsync(stopping, () => streamCame = true);
            try
            {
                Publish(await work(stopping.Token).ConfigureAwait(false));
            }
            finally
            {
                await stopping.CancelAsync().ConfigureAwait(false);
                await watching.ConfigureAwait(false);
            }
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // The app is closing.
            Publish(before);
        }
        catch (Exception) when (streamCame)
        {
            log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.AppUpdate, $"stopped {step}: a stream began");
            Publish(before with { Problem = AppUpdateProblem.StreamOn });
        }
        catch (Exception ex)
        {
            Fail(before, ifItFails, ex);
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private async Task StopWhenStreamComesAsync(CancellationTokenSource stopping, Action came)
    {
        try
        {
            while (true)
            {
                await Task.Delay(StreamCheckInterval, timeProvider, stopping.Token).ConfigureAwait(false);
                if (streamOn())
                {
                    came();
                    await stopping.CancelAsync().ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The work ended, or was just stopped above.
        }
    }

    private void Refuse(AppUpdateState before)
    {
        log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.AppUpdate, "updates wait: there is a stream");
        Publish(before with { Problem = AppUpdateProblem.StreamOn });
    }

    // Any kind of error: a library is behind the updater, and the person has to be able to try again. Only the kind goes to the log: a
    // message can carry a folder of the person (P11).
    private void Fail(AppUpdateState before, AppUpdateProblem problem, Exception ex)
    {
        log.Write(DiagnosticLevel.Warning, Area, DiagnosticEvents.AppUpdateFailed, $"{problem}: {ex.GetType().Name}");
        Publish(before with { Problem = problem });
    }

    private void Publish(AppUpdateState state)
    {
        _state = state;
        Changed?.Invoke();
    }
}
