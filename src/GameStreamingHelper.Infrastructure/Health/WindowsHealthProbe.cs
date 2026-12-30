using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Infrastructure.CloseGame;
using GameStreamingHelper.Infrastructure.Fps;
using GameStreamingHelper.Infrastructure.Monitoring;
using GameStreamingHelper.Infrastructure.Playnite;
using GameStreamingHelper.Infrastructure.Sunshine;

namespace GameStreamingHelper.Infrastructure.Health;

/// <summary><see cref="IHealthProbe"/> over Windows.</summary>
/// <param name="sunshine">The Sunshine of the PC; only the tests give another one.</param>
/// <param name="programFiles">Program Files; only the tests give another one.</param>
public sealed class WindowsHealthProbe(WindowsSunshineConfiguration? sunshine = null, string? programFiles = null) : IHealthProbe
{
    // The folder of its makers (the name can have an ending), and the settings of the updater inside it.
    private const string MakerFolders = "Nefarius Software Solutions*";
    private const string UpdaterSettings = "*Updater*.ini";
    private const string OldUpdateAddress = "vigem.org";

    private readonly WindowsSunshineConfiguration _sunshine = sunshine ?? new WindowsSunshineConfiguration();
    private readonly string _programFiles = programFiles ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    private readonly string _appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    private readonly WindowsElevatedCloseSetup _administrator = new();
    private readonly PlayniteExtensionService _extension = PlayniteExtensionFiles.Service();

    public string? FindSunshineLog() => _sunshine.FindLog();

    public bool FileExists(string path) => File.Exists(path);

    public IReadOnlyList<string> SampleLog(string path) => SunshineLogSampler.Read(path);

    public bool HasOldViGEmBusUpdater() =>
        Directory.EnumerateDirectories(_programFiles, MakerFolders)
            .SelectMany(maker => Directory.EnumerateFiles(maker, UpdaterSettings, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2 }))
            .Any(file => File.ReadAllText(file).Contains(OldUpdateAddress, StringComparison.OrdinalIgnoreCase));

    public RtssFacts Rtss()
    {
        bool isRunning = RtssStartTask.IsRunning();
        return new RtssFacts(
            isRunning,
            CanStart: !isRunning && RtssStartTask.CanStart(),
            RtssProfileAccess.Check() switch
            {
                RtssProfileAccessStatus.Granted => true,
                RtssProfileAccessStatus.Missing => false,
                _ => null,
            });
    }

    public PlayniteOwnFacts Playnite(string? folder) => PlayniteOwnSettings.Read(folder, _appData);

    public PlayniteExtensionState Extension(string? folder) =>
        _extension.GetState(folder ?? _extension.SuggestFolder(_appData));

    public Task<ElevatedCloseSetupState> AdministratorAsync(CancellationToken cancellationToken) => _administrator.GetStateAsync(cancellationToken);

    public int WindowsBuild() => Environment.OSVersion.Version.Build;
}
