using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Domain;

namespace GameStreamingHelper.Infrastructure.Startup;

/// <summary>
/// Where the app is, for the gate, which lives in a folder of its own and has to open it even when it is stuck (docs/adr/0027, decision of
/// E13). The app writes it down at each start. Also compiled into GameStreamingHelper.LaunchWait by link: only the framework, Domain and
/// Application.
/// </summary>
/// <param name="path">The file with the path of the app, and nothing else.</param>
/// <param name="gateFolder">The app of the zip is next to the gate.</param>
/// <param name="localAppData">Where the installer puts the app (docs/adr/0028).</param>
public sealed class AppProgramNote(string path, string gateFolder, string localAppData)
{
    /// <summary>The identity of the package, in <c>scripts/make-installer.ps1</c>.</summary>
    public const string InstallFolderName = ProductName.Id + "App";

    private const string ProgramName = ProductName.Id + ".exe";

    public static AppProgramNote ForThisPerson() => new(
        AppDataFolder.In("app-path.txt"), AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// <summary>The full path of the app; null when there is none.</summary>
    public string? Find()
    {
        string?[] places =
        [
            Path.Combine(gateFolder, ProgramName),
            Read(),
            Path.Combine(localAppData, InstallFolderName, "current", ProgramName),
        ];
        return places.FirstOrDefault(place =>
            Path.IsPathFullyQualified(place ?? string.Empty)
            && Path.GetFileName(place)!.Equals(ProgramName, StringComparison.OrdinalIgnoreCase)
            && File.Exists(place));
    }

    /// <summary>Only when it changed. If it cannot be written, the gate still has the other places.</summary>
    public void Write(string program)
    {
        if (program == Read())
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, program);
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The next start tries again.
        }
    }

    private string? Read()
    {
        try
        {
            return File.ReadAllText(path).Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
