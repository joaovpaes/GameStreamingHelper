using System.IO;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Monitoring;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Diagnostics;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Programs;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Components;
using GameStreamingHelper.Infrastructure.Controller;
using GameStreamingHelper.Infrastructure.Diagnostics;
using GameStreamingHelper.Infrastructure.Health;
using GameStreamingHelper.Infrastructure.Monitoring;
using GameStreamingHelper.Infrastructure.Programs;
using GameStreamingHelper.Infrastructure.Session;
using GameStreamingHelper.Infrastructure.Settings;
using GameStreamingHelper.Infrastructure.Sunshine;

namespace GameStreamingHelper.App.Services;

/// <summary>
/// Collects and writes a v2 diagnostic package (ADR 0038), the same way for every trigger
/// (<c>--diagnose</c> and the Log screen). Read-only on the PC; it only writes the package.
/// </summary>
internal static class DiagnosticPackageCreator
{
    /// <summary>
    /// <paramref name="hours"/> null means the last session. <paramref name="trigger"/> goes into
    /// the package's reason. Disk errors while writing are thrown to the caller.
    /// </summary>
    public static async Task<CreatedPackage> CreateAsync(int? hours, string trigger, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.Now;
        var choice = LastSessionWindow.Choose(
            hours,
            LastSessionWindow.Find(AppLogSource.ReadEntries(FileDiagnosticLog.DefaultPath)),
            now.LocalDateTime);
        var window = choice.Window;
        var settings = await ReadSettingsAsync(cancellationToken).ConfigureAwait(false);
        string? playnite = settings?.Playnite?.Folder;
        var collector = new DiagnosticPackageCollector(
        [
            new AppLogSource(FileDiagnosticLog.DefaultPath),
            new StateSource(FileSessionSnapshotStore.DefaultPath(), AppHost.PausedGamePath),
            new SettingsSource(AppHost.SettingsPath),

            // Before the other programs: their environment lines are the first to be cut.
            new SystemSource(new WindowsSystemFactsReader(), new XInputGamepadReader(), InstalledVersions.Read(settings?.SunshineLogPath), Environment.ProcessId),
            new ComponentsSource(new WindowsInstalledComponents(() => playnite)),
            new HealthSource(HealthOf(settings)),
            new SunshineSource(settings?.SunshineLogPath, () => new WindowsSystemFactsReader().VirtualGamepadDriver()?.Installed),
            new PlayniteSource(playnite ?? InstalledPlayniteData(), PlayniteProgramFolders(playnite)),
            new WindowsEventSource(new WindowsEventLogReader()),
        ]);

        string text = DiagnosticPackageBuilder.Build(new DiagnosticPackageInput
        {
            GeneratedAt = now,
            AppVersion = AppHost.AppVersion,
            OsVersion = Environment.OSVersion.Version.ToString(),
            Window = window,
            Reason = trigger + " (" + choice.Description + ")",
            Sources = await collector.CollectAsync(window, cancellationToken).ConfigureAwait(false),
            MachineName = Environment.MachineName,
            UserName = Environment.UserName,
        });

        string path = DiagnosticPackageFiles.Write(DiagnosticPackageFiles.DefaultFolder, now, text);
        return new CreatedPackage(path, LogRedactor.CountHidden(text));
    }

    /// <summary>What the Health screen tells, read here again: the package can be made without the app open.</summary>
    private static HealthReader HealthOf(AppSettings? settings)
    {
        var fixedPrograms = new FixedProgramFiles(AppContext.BaseDirectory, Path.Combine(AppDataFolder.Path, FixedProgramRule.FolderName));
        var sunshine = new SunshineSetupService(
            new WindowsSunshineConfiguration(),
            fixedPrograms.FixedFolder,
            () => FixedProgramRule.Files.All(fixedPrograms.IsThere),
            () => false,
            NullDiagnosticLog.Instance,
            () => settings?.Features.IsEnabled(FeatureCatalog.RescueKey) == true);
        var trigger = new MissingTriggerWatch(new TriggerFiles(), new CurrentSettingsHolder(settings ?? AppSettings.CreateDefault()), AppContext.BaseDirectory);
        return new HealthReader(
            new WindowsInstalledComponents(() => settings?.Playnite.Folder),
            new WindowsSystemFactsReader(),
            new WindowsHealthProbe(),
            () => settings,
            () =>
            {
                sunshine.Look();
                return sunshine.State;
            },
            () =>
            {
                trigger.Check();
                return trigger.Missing.Count > 0;
            },
            NullDiagnosticLog.Instance);
    }

    /// <summary>settings.json, for what runs without the app; null when unreadable.</summary>
    internal static async Task<AppSettings?> ReadSettingsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var loaded = await new SettingsService(new FileSettingsFileStore())
                .ReadAsync(AppHost.SettingsPath, cancellationToken).ConfigureAwait(false);
            return loaded.Settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string InstalledPlayniteData() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Playnite");

    // Portable: the program sits with the data. Installed: in the local application data.
    private static List<string> PlayniteProgramFolders(string? chosen)
    {
        string installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Playnite");
        return chosen is null ? [installed] : [chosen, installed];
    }
}
