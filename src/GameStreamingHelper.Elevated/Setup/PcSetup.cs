using GameStreamingHelper.Elevated.Sunshine;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Elevated.Setup;

/// <summary>Installs the programs and then changes Sunshine (docs/adr/0017-fechar-jogo-de-administrador.md, section 13). Each half refuses what it
/// always refused; this only puts them in order.</summary>
/// <param name="install">Installs the programs: <see cref="Components.ComponentSetup.Install"/>.</param>
/// <param name="isAnySunshineThere">Some Sunshine is on the PC, or left files on it.</param>
/// <param name="sunshine">Changes the Sunshine that is on the PC when it is asked; null when there is none.</param>
internal sealed class PcSetup(Func<IReadOnlyList<ApprovedComponent>, int> install, Func<bool> isAnySunshineThere, Func<SunshineChanger?> sunshine)
{
    public int Run(PcSetupOrder order)
    {
        // Before anything: later, the new one and one the app did not see look the same.
        bool wasThere = isAnySunshineThere();
        int installed = install(order.Programs);
        return ComponentSetupAnswer.IsAnswer(installed) ? PcSetupAnswer.Of(installed, Change(order, wasThere, installed)) : installed;
    }

    /// <summary>Null when there is nothing to try.</summary>
    private int? Change(PcSetupOrder order, bool wasThere, int installed)
    {
        // Told to use a driver that is not there, Sunshine would create no controller at all.
        var parts = IsAskedAndGone(order, ComponentId.ViGEmBus, installed) ? order.Parts & ~SunshineParts.Controller : order.Parts;
        if (parts == SunshineParts.None || (order.Fingerprint is null && IsAskedAndGone(order, ComponentId.Sunshine, installed)))
        {
            return null;
        }

        if (order.Fingerprint is null && wasThere)
        {
            // Its files may say anything, and nobody saw them.
            return (int)SunshineSetupExitCode.Changed;
        }

        return sunshine() switch
        {
            null => (int)SunshineSetupExitCode.NotFound,
            { } changer when order.Fingerprint is { } seen => changer.Apply(seen, parts),
            { } changer => changer.ApplyToNew(parts),
        };
    }

    private static bool IsAskedAndGone(PcSetupOrder order, ComponentId id, int installed) =>
        order.Programs.Any(program => program.Id == id)
        && ComponentSetupAnswer.For(id, installed) is not (ComponentSetupOutcome.Done or ComponentSetupOutcome.RestartNeeded);
}
