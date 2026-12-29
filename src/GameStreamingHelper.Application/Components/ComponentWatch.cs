using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Components;

/// <summary>
/// Tells the person, once while the app is open, that a program has a newer approved version
/// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3). It asks nothing of the internet: the approved versions come with the
/// app. Downloading and installing stay with the person.
/// </summary>
/// <param name="components">Who looks.</param>
/// <param name="flags">The switch: off, nothing here happens.</param>
/// <param name="streamOn">Whether there is a stream, or something of one.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="log">The log.</param>
public sealed class ComponentWatch(
    ComponentService components, IFeatureFlags flags, Func<bool> streamOn, TimeProvider timeProvider, IDiagnosticLog log)
{
    /// <summary>After the look for a new version of the app, which also starts with Windows.</summary>
    public static readonly TimeSpan FirstRound = TimeSpan.FromMinutes(3);

    public static readonly TimeSpan RoundInterval = TimeSpan.FromMinutes(5);

    private volatile bool _done;

    /// <summary>Raised on a background thread with the programs that can be updated.</summary>
    public event Action<IReadOnlyList<ComponentId>>? Waiting;

    /// <summary>The person saw the programs on the screen of the app: no notice.</summary>
    public void Seen() => _done = true;

    /// <summary>Ends after the first look outside a stream: nothing changes until the app opens again.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(FirstRound, timeProvider, cancellationToken).ConfigureAwait(false);
            while (!Round())
            {
                await Task.Delay(RoundInterval, timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The app is closing.
        }
    }

    /// <summary>True when there is nothing left to do.</summary>
    public bool Round()
    {
        if (_done)
        {
            return true;
        }

        if (!flags.IsEnabled(FeatureCatalog.ComponentsKey) || streamOn() || components.IsBusy)
        {
            return false;
        }

        components.Look();
        _done = true;
        List<ComponentState> old = [.. components.All.Where(state => state.Standing == ComponentStanding.Old)];
        if (old.Count > 0)
        {
            log.Write(
                DiagnosticLevel.Info, "app", DiagnosticEvents.Component,
                "a newer version is approved: " + string.Join(", ", old.Select(state => $"{state.Id} {state.Version}")));
            Waiting?.Invoke([.. old.Select(state => state.Id)]);
        }

        return true;
    }
}
