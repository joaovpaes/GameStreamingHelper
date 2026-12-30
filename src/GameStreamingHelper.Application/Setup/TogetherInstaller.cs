using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Setup;

/// <summary>
/// The installer of the programs for the whole PC, which can also take a change in Sunshine along, so the person answers one prompt instead of two
/// (P4). Without <see cref="TakeAlong"/> it is only the installer.
/// </summary>
/// <param name="alone">Installs the programs and nothing else.</param>
/// <param name="both">Does the two.</param>
public sealed class TogetherInstaller(IComponentInstaller alone, IPcSetup both) : IComponentInstaller
{
    private readonly Lock _gate = new();
    private Change? _asked;
    private bool _wentAlong;
    private SunshineSetupResult? _answer;

    public bool IsOpen(ComponentId id) => alone.IsOpen(id);

    /// <summary>For the next installation.</summary>
    /// <param name="seen">The files of Sunshine the person saw; null when there was none.</param>
    /// <param name="parts">What the person chose, asked only when the installer runs: Playnite comes before it, and may have failed.</param>
    /// <param name="controllerWaits">The driver of the controller is one of the programs: if it does not get as far as the installer, Sunshine is not
    /// told to use it. It would create no controller at all.</param>
    public void TakeAlong(SunshineFiles? seen, Func<SunshineParts> parts, bool controllerWaits)
    {
        ArgumentNullException.ThrowIfNull(parts);
        lock (_gate)
        {
            _asked = new Change(seen, parts, controllerWaits);
            (_wentAlong, _answer) = (false, null);
        }
    }

    /// <summary>After it, the next installation is only an installation again.</summary>
    /// <returns>Whether the installer ran, so the person already answered a prompt; and how the change ended, null when it was not tried, because
    /// what it needs did not install.</returns>
    public (bool WentAlong, SunshineSetupResult? Result) TakeAnswer()
    {
        lock (_gate)
        {
            var answer = (_wentAlong, _answer);
            (_asked, _wentAlong, _answer) = (null, false, null);
            return answer;
        }
    }

    public async Task<IReadOnlyList<ComponentInstallResult>> InstallAsync(IReadOnlyList<ApprovedComponent> components, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(components);
        Change? change;
        lock (_gate)
        {
            (change, _asked) = (_asked, null);
            _wentAlong |= change is not null;
        }

        var parts = change?.Parts() ?? SunshineParts.None;
        if (change is { ControllerWaits: true } && !Has(ComponentId.ViGEmBus))
        {
            parts &= ~SunshineParts.Controller;
        }

        // Without the Sunshine of this run there is nothing nobody saw.
        if (change is null || parts == SunshineParts.None || (change.Seen is null && !Has(ComponentId.Sunshine)))
        {
            return await alone.InstallAsync(components, cancellationToken).ConfigureAwait(false);
        }

        var result = await both.RunAsync(components, change.Seen, parts, cancellationToken).ConfigureAwait(false);
        lock (_gate)
        {
            _answer = result.Sunshine;
        }

        return result.Programs;

        bool Has(ComponentId id) => components.Any(component => component.Id == id);
    }

    private sealed record Change(SunshineFiles? Seen, Func<SunshineParts> Parts, bool ControllerWaits);
}
