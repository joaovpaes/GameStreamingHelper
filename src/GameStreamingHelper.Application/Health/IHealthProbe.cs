using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Playnite;

namespace GameStreamingHelper.Application.Health;

/// <summary>What only the Health screen asks the PC. It reads as a normal user and changes nothing (P8).</summary>
public interface IHealthProbe
{
    /// <summary>Where Sunshine writes its log now; null when there is no Sunshine this app can set up.</summary>
    string? FindSunshineLog();

    bool FileExists(string path);

    /// <summary>Some lines of the beginning and of the end of a log.</summary>
    IReadOnlyList<string> SampleLog(string path);

    /// <summary>An updater of an old ViGEmBus is on the PC and asks at the address its makers gave up (ADR 0042, CT3).</summary>
    bool HasOldViGEmBusUpdater();

    RtssFacts Rtss();

    /// <param name="folder">Where Playnite keeps its data; null for the usual place.</param>
    PlayniteOwnFacts Playnite(string? folder);

    /// <param name="folder">Where Playnite keeps its data; null for the usual place.</param>
    PlayniteExtensionState Extension(string? folder);

    Task<ElevatedCloseSetupState> AdministratorAsync(CancellationToken cancellationToken);

    int WindowsBuild();
}
