using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Infrastructure.Sunshine;

namespace GameStreamingHelper.App.Services;

/// <summary>What would change in Sunshine for the app to work (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E52).</summary>
internal sealed partial class AppHost
{
    /// <summary>Null until <see cref="PrepareSunshine"/>: the UI tests never read or change the Sunshine of the PC.</summary>
    internal SunshineSetupService? Sunshine { get; private set; }

    internal void PrepareSunshine()
    {
        UseSunshine(
            new WindowsSunshineConfiguration(),
            FixedPrograms.FixedFolder,
            () => FixedPrograms.AreThere,
            () => IsStreamOn(_store),
            new SunshineCoverFiles(FixedPrograms.FixedFolder, path => CurtainCoverStore.DrawForMoonlight(path, _diagnosticLog)));

        // The commands can only be shown once there is something for them to run.
        FixedPrograms.Arrived += LookAtSunshine;

        // Sunshine may have just come, or the driver of the controller.
        if (Components is { } components)
        {
            components.Changed += () =>
            {
                if (!components.IsBusy)
                {
                    LookAtSunshine();
                }
            };
        }
    }

    internal void UseSunshine(
        ISunshineConfiguration sunshine, string programsFolder, Func<bool> programsThere, Func<bool> streamOn, ISunshineCovers? covers = null) =>
        Sunshine = new SunshineSetupService(
            sunshine,
            programsFolder,
            programsThere,
            streamOn,
            _diagnosticLog,
            () => new FeatureFlags(Settings).IsEnabled(FeatureCatalog.RescueKey),
            covers);

    /// <summary>Reads the files of Sunshine again, away from the thread of the screen; only with the switch on.</summary>
    internal void LookAtSunshine()
    {
        if (Sunshine is { } sunshine && new FeatureFlags(Settings).IsEnabled(FeatureCatalog.SunshineSetupKey))
        {
            Fire(Task.Run(sunshine.Look), "programs", "look at Sunshine");
        }
    }
}
