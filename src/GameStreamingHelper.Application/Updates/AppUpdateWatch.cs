using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Domain.Features;

namespace GameStreamingHelper.Application.Updates;

/// <summary>
/// Looks for a new version by itself and has the person told, never with a stream on
/// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3). Downloading and installing stay with the person.
/// </summary>
/// <param name="updates">Who looks.</param>
/// <param name="flags">The switch: off, nothing here happens.</param>
/// <param name="streamOn">Whether there is a stream, or something of one.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="log">The log.</param>
public sealed class AppUpdateWatch(
    AppUpdateService updates, IFeatureFlags flags, Func<bool> streamOn, TimeProvider timeProvider, IDiagnosticLog log)
{
    /// <summary>Right after Windows starts, the internet may not be there yet and the PC has more to do.</summary>
    public static readonly TimeSpan FirstRound = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan RoundInterval = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan LookInterval = TimeSpan.FromDays(1);

    /// <summary>After a look that failed.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);

    private DateTimeOffset _nextLook = DateTimeOffset.MinValue;
    private volatile string? _told;

    /// <summary>A version waits for the person: to be downloaded or, if it is on the PC already, to be installed. Raised on a background
    /// thread, once for each version while the app is open, and again when a stream had stopped what the person asked for.</summary>
    public event Action<AppUpdate>? Waiting;

    /// <summary>The person saw this version on the screen of the app: no notice about it.</summary>
    public void Seen(string version) => _told = version;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(FirstRound, timeProvider, cancellationToken).ConfigureAwait(false);
            while (true)
            {
                try
                {
                    await RoundAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // One bad round must not stop the next ones.
                    log.Write(DiagnosticLevel.Error, "app", DiagnosticEvents.AppUpdateFailed, "round failed: " + ex.GetType().Name);
                }

                await Task.Delay(RoundInterval, timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The app is closing.
        }
    }

    public async Task RoundAsync(CancellationToken cancellationToken)
    {
        if (!flags.IsEnabled(FeatureCatalog.AppUpdatesKey) || streamOn())
        {
            return;
        }

        if (updates.ForgetStream())
        {
            // The stream that stopped it is over: ask again.
            _told = null;
            _nextLook = updates.State.Update is null ? DateTimeOffset.MinValue : _nextLook;
        }

        if (timeProvider.GetUtcNow() >= _nextLook && !updates.IsBusy)
        {
            bool didNotComeIn = updates.State.Problem == AppUpdateProblem.NotInstalled;
            await updates.LookAsync(cancellationToken).ConfigureAwait(false);
            var state = updates.State;
            _nextLook = timeProvider.GetUtcNow() + (state.Problem == AppUpdateProblem.None ? LookInterval : RetryInterval);
            if (didNotComeIn)
            {
                // The person was just told about this one, when the app opened.
                _told = state.Update?.Version;
            }
        }

        if (updates.State is { Step: AppUpdateStep.Available or AppUpdateStep.Downloaded, Update: { } update } && update.Version != _told)
        {
            _told = update.Version;
            Waiting?.Invoke(update);
        }
    }
}
