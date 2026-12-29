using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Infrastructure.Components;
using GameStreamingHelper.Infrastructure.Diagnostics;
using GameStreamingHelper.Infrastructure.Display;
using GameStreamingHelper.Infrastructure.Health;
using GameStreamingHelper.Infrastructure.Playnite;
using GameStreamingHelper.Infrastructure.Startup;

namespace GameStreamingHelper.App.Services;

/// <summary>Whether the PC is ready for a stream (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5).</summary>
internal sealed partial class AppHost
{
    /// <summary>Null until <see cref="PrepareHealth"/>: the UI tests never read or change the PC.</summary>
    internal HealthService? Health { get; private set; }

    internal bool HealthOn => Health is not null && new FeatureFlags(Settings).IsEnabled(FeatureCatalog.SetupAssistantKey);

    /// <summary>After <see cref="PrepareComponents"/> and <see cref="PrepareSunshine"/>, which it uses.</summary>
    internal void PrepareHealth()
    {
        if (Components is not { } components)
        {
            return;
        }

        var probe = new WindowsHealthProbe();
        var reader = new HealthReader(
            new WindowsInstalledComponents(() => Settings.Current.Playnite.Folder),
            new WindowsSystemFactsReader(),
            probe,
            () => Settings.Current,
            LookAtSunshineNow,
            () => MissingTrigger.Missing.Count > 0,
            _diagnosticLog);
        var fixes = new HealthFixes(
            probe,
            new WindowsHealthActions(),
            components,
            PlayniteExtensionFiles.Service(),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            () => Settings.Current,
            UpdateSettingsAsync);
        UseHealth(new HealthService(reader.ReadAsync, fixes.RunAsync, () => IsStreamOn(_store), TimeProvider.System, _diagnosticLog));
        UseAssistant(fixes.RunAsync, new WindowsStartupRegistration(), WindowsScreenResolutions.Current, WindowsScreenResolutions.List, () => IsStreamOn(_store));

        FixedPrograms.Arrived += CheckHealth;
        components.Changed += () =>
        {
            if (!components.IsBusy)
            {
                CheckHealth();
            }
        };
        if (_watcher is { } watcher)
        {
            watcher.SessionEnded += () => AskHealth(health => health.CheckAfterStreamAsync(_stopping.Token), "check the PC after a stream");
        }

        CheckHealth();
    }

    internal void UseHealth(HealthService health) => Health = health;

    /// <summary>Reads the PC again, away from the thread of the screen; only with the switch on.</summary>
    internal void CheckHealth() => AskHealth(health => health.CheckAsync(_stopping.Token), "check the PC");

    private void AskHealth(Func<HealthService, Task> ask, string what)
    {
        if (Health is { } health && HealthOn)
        {
            Fire(Task.Run(() => ask(health)), "health", what);
        }
    }

    private SunshineSetupState? LookAtSunshineNow()
    {
        Sunshine?.Look();
        return Sunshine?.State;
    }
}
