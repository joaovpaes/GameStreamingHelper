using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Components;

/// <summary>Brings the files of the approved list, and keeps them until they are installed.</summary>
public interface IComponentDownloads
{
    /// <summary>The whole approved file is on the PC. Reads all of it.</summary>
    bool IsHere(ApprovedComponent component);

    /// <summary>Only an approved file is kept. No internet or no room comes as an exception.</summary>
    /// <param name="component">Which one.</param>
    /// <param name="progress">Told from 0 to 100.</param>
    /// <param name="cancellationToken">Stops it halfway; what came is thrown away.</param>
    Task<ComponentDownloadEnd> DownloadAsync(ApprovedComponent component, Action<int> progress, CancellationToken cancellationToken);

    /// <summary>Throws the file away; nothing happens when it is not there.</summary>
    void Delete(ApprovedComponent component);
}

public enum ComponentDownloadEnd
{
    /// <summary>The approved file is on the PC.</summary>
    Here,

    /// <summary>What came is not the approved file, and was thrown away.</summary>
    WrongFile,

    /// <summary>The site was found and gave no answer, or answered that it cannot give the file.</summary>
    SiteOut,
}

public enum ComponentInstallOutcome
{
    Done,

    /// <summary>Installed; Windows has to restart before it works.</summary>
    RestartNeeded,

    /// <summary>The administrator prompt was refused.</summary>
    NotAllowed,

    /// <summary>The administrator prompt was approved with another account.</summary>
    OtherAccount,

    /// <summary>A stream began before its turn.</summary>
    StreamOn,

    /// <summary>The program is in use, and its installer would ask to restart the PC.</summary>
    InUse,

    /// <summary>The file is not the approved one any more.</summary>
    WrongFile,

    /// <summary>Windows is installing something else.</summary>
    Busy,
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

    /// <summary>One result for each, in the same order.</summary>
    Task<IReadOnlyList<ComponentInstallResult>> InstallAsync(IReadOnlyList<ApprovedComponent> components, CancellationToken cancellationToken);
}
