namespace GameStreamingHelper.Application.Updates;

/// <summary>A version newer than the installed one.</summary>
/// <param name="Version">As the person reads it, such as <c>0.3.1</c>.</param>
/// <param name="Bytes">How much there is to download.</param>
/// <param name="Downloaded">It is on the PC already and only waits for the click.</param>
public sealed record AppUpdate(string Version, long Bytes, bool Downloaded);

/// <summary>Finds, brings and installs a version of the app. Only for the copy that came from the installer
/// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 3). What goes wrong (no internet, a broken file) comes as an
/// exception of any kind: a library is behind it.</summary>
public interface IAppUpdater
{
    string CurrentVersion { get; }

    /// <summary>The newest stable version, or null when the installed one is as new.</summary>
    Task<AppUpdate?> LookAsync(CancellationToken cancellationToken);

    /// <summary>Brings the version of the last look, and checks that it came whole.</summary>
    /// <param name="progress">Told from 0 to 100.</param>
    /// <param name="cancellationToken">Stops it halfway; what came is thrown away.</param>
    Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken);

    /// <summary>Leaves a program waiting for this one to close: it installs the downloaded version and opens the app again. When it cannot
    /// install, it opens the version that was there.</summary>
    /// <param name="restartArguments">For the app that opens after it.</param>
    void InstallOnceClosed(IReadOnlyList<string> restartArguments);
}
