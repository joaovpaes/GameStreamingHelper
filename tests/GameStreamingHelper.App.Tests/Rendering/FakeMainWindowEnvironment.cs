using System.Windows;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Domain.Transitions;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>Fixed answers for what the main window reads from the PC, and a list of every change asked
/// (so a test can tell the window stayed on the fake).</summary>
internal sealed class FakeMainWindowEnvironment : IMainWindowEnvironment
{
    public List<string> Calls { get; } = [];

    public PlayniteExtensionService Playnite { get; init; } = new(new NothingOnDisk(), @"X:\playnite-extension");

    /// <summary>How allowing or removing the administrator permission ends.</summary>
    public ElevatedCloseSetupOutcome SetupOutcome { get; init; } = ElevatedCloseSetupOutcome.Done;

    public string AppDataFolder => @"X:\AppData";

    public string AppVersion => "0.0.0";

    public bool IsStartupEnabled() => false;

    public void EnableStartup(string exePath) => Calls.Add("EnableStartup");

    public void DisableStartup() => Calls.Add("DisableStartup");

    public Task<ElevatedCloseSetupState> GetElevatedCloseStateAsync(CancellationToken cancellationToken) =>
        Task.FromResult(ElevatedCloseSetupState.NotAllowed);

    public Task<ElevatedCloseSetupResult> InstallElevatedCloseAsync(CancellationToken cancellationToken)
    {
        Calls.Add("InstallElevatedClose");
        return Task.FromResult(new ElevatedCloseSetupResult(SetupOutcome));
    }

    public Task<ElevatedCloseSetupResult> UninstallElevatedCloseAsync(CancellationToken cancellationToken)
    {
        Calls.Add("UninstallElevatedClose");
        return Task.FromResult(new ElevatedCloseSetupResult(ElevatedCloseSetupOutcome.Done));
    }

    public bool IsRtssRunning() => false;

    public int? Rate { get; set; } = 180;

    public int? ScreenRate() => Rate;

    public IReadOnlyCollection<CurtainLauncher> InstalledStores { get; set; } =
        [CurtainLauncher.Steam, CurtainLauncher.Ea, CurtainLauncher.BattleNet];

    public IReadOnlyCollection<CurtainLauncher> FindStores() => InstalledStores;

    public void ExitApp() => Calls.Add("ExitApp");

    /// <summary>The windows asked for, which are never shown.</summary>
    public List<Window> Windows { get; } = [];

    public void OpenWindow(Window window, Window owner) => Windows.Add(window);

    /// <summary>Nothing on the PC opens links like that.</summary>
    public bool LinkFails { get; set; }

    public void OpenLink(Uri link)
    {
        Calls.Add("OpenLink " + link.AbsoluteUri);
        if (LinkFails)
        {
            throw new System.ComponentModel.Win32Exception();
        }
    }

    public IReadOnlyList<string>? ReadLogLines(int maxLines)
    {
        // A question, not a change: it does not go in Calls.
        return [
            "2026-12-10 10:00:00.000 [INFO] session#1: Session started",
            "2026-12-10 10:00:01.000 [WARNING] overlay#2: Profile applied with one warning",
            "2026-12-10 10:00:02.000 [INFO] overlay#3: shown",
        ];
    }

    private sealed class NothingOnDisk : IPlayniteFiles
    {
        public bool DirectoryExists(string path) => false;

        public bool FileExists(string path) => false;

        public string? ReadText(string path) => null;

        public void ReplaceDirectory(string source, string destination) => throw new InvalidOperationException("the fake disk is read only");

        public void DeleteDirectory(string path) => throw new InvalidOperationException("the fake disk is read only");

        public bool IsPlayniteOpen() => false;
    }
}
