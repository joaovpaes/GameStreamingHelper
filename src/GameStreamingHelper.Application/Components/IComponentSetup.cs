using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Components;

/// <summary>Brings the files of the approved list, and keeps them until they are installed.</summary>
public interface IComponentDownloads
{
    /// <summary>The whole approved file is on the PC. Reads all of it.</summary>
    bool IsHere(ApprovedComponent component);

    /// <summary>False when what came is not the approved file; then nothing is kept. No internet or no room comes as an exception.</summary>
    /// <param name="component">Which one.</param>
    /// <param name="progress">Told from 0 to 100.</param>
    /// <param name="cancellationToken">Stops it halfway; what came is thrown away.</param>
    Task<bool> DownloadAsync(ApprovedComponent component, Action<int> progress, CancellationToken cancellationToken);

    /// <summary>Throws the file away; nothing happens when it is not there.</summary>
    void Delete(ApprovedComponent component);
}

public enum ComponentInstallOutcome
{
    Done,

    /// <summary>Installed; Windows has to restart before it works.</summary>
    RestartNeeded,

    /// <summary>The administrator prompt was refused.</summary>
    NotAllowed,
    Failed,
}

/// <param name="Outcome">How it went.</param>
/// <param name="Code">What the installer answered, for the log.</param>
public sealed record ComponentInstallResult(ComponentInstallOutcome Outcome, int? Code = null);

/// <summary>Runs the downloaded installers, without a window. It checks each file again right before running it.</summary>
public interface IComponentInstaller
{
    /// <summary>The program is open, and its installer cannot replace it like that.</summary>
    bool IsOpen(ComponentId id);

    Task<ComponentInstallResult> InstallAsync(IReadOnlyList<ApprovedComponent> components, CancellationToken cancellationToken);
}
