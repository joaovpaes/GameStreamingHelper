using System.Diagnostics;
using GameStreamingHelper.Application.Playnite;

namespace GameStreamingHelper.Infrastructure.Playnite;

/// <summary>The disk operations of <see cref="PlayniteExtensionService"/>.</summary>
/// <param name="playniteProcesses">The programs that count as Playnite; null for its own two.</param>
public sealed class FilePlayniteFiles(IReadOnlyList<string>? playniteProcesses = null) : IPlayniteFiles
{
    private readonly IReadOnlyList<string> _playniteProcesses = playniteProcesses ?? ["Playnite.FullscreenApp", "Playnite.DesktopApp"];

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public bool FileExists(string path) => File.Exists(path);

    public string? ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The old folder is first renamed aside, which fails as a whole while Playnite holds the extension's DLL (E12a):
    /// then nothing changed and the caller reports the error. A plain recursive delete could stop halfway and leave a
    /// folder without its manifest, which the installer would no longer recognize as its own.
    /// </summary>
    public void ReplaceDirectory(string source, string destination)
    {
        string? aside = MoveAside(destination);
        try
        {
            CopyDirectory(source, destination);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (aside is not null)
            {
                TryDelete(destination);
                Directory.Move(aside, destination);
            }

            throw;
        }

        if (aside is not null)
        {
            TryDelete(aside);
        }
    }

    public void DeleteDirectory(string path)
    {
        string? aside = MoveAside(path);
        if (aside is not null)
        {
            TryDelete(aside);
        }
    }

    public bool IsPlayniteOpen() => _playniteProcesses.Any(IsRunning);

    private static bool IsRunning(string name)
    {
        Process[] found = Process.GetProcessesByName(name);
        foreach (Process process in found)
        {
            process.Dispose();
        }

        return found.Length > 0;
    }

    /// <summary>Renames the folder next to itself; null when there is none. Throws, changing nothing, when a file in
    /// it is in use.</summary>
    private static string? MoveAside(string path)
    {
        if (!Directory.Exists(path))
        {
            return null;
        }

        string aside = path + ".old";
        TryDelete(aside);
        Directory.Move(path, aside);
        return aside;
    }

    /// <summary>Best effort. The rename just proved no file of the <c>.old</c> folder is in use, so the delete fails
    /// only on a rare disk error; the next install or remove retries it.</summary>
    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left for the next install.
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
        }

        foreach (string directory in Directory.GetDirectories(source))
        {
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }
    }
}
