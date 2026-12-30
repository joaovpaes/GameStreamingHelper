using System.Security;
using System.Text.Json;
using GameStreamingHelper.Application.Settings;
using Microsoft.Win32;

namespace GameStreamingHelper.Infrastructure.Launcher;

/// <summary>
/// Where the full-screen Playnite of this person is (addendum 16 of docs/adr/0062-porteiro-da-transmissao-playnite-ja-aberto.md), so that Sunshine
/// can be told to open "Playnite" and not a folder. Only reads. Like <see cref="WindowsLaunchWaitTarget"/>, this file is also compiled into
/// GameStreamingHelper.LaunchWait by link: no reflection, only the framework and the Application layer.
/// </summary>
/// <param name="user">HKCU, or another root in the tests.</param>
/// <param name="settingsPath">The settings of the app, with the folder of a portable Playnite.</param>
/// <param name="localAppData">Where its installer puts it unless told otherwise.</param>
public sealed class WindowsPlayniteLocator(RegistryKey user, string settingsPath, string localAppData)
{
    public const string ProgramName = "Playnite.FullscreenApp.exe";

    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Playnite_is1";

    public static WindowsPlayniteLocator ForThisPerson() => new(
        Registry.CurrentUser, AppDataFolder.In("settings.json"), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// <summary>The full path of the program; null when there is no Playnite.</summary>
    public string? Find()
    {
        // In the settings of an installed one the folder is that of its data: no program there, and the next one counts.
        string?[] folders = [ChosenInTheApp(), Installed(), Path.Combine(localAppData, "Playnite")];
        return folders
            .Where(folder => Path.IsPathFullyQualified(folder ?? string.Empty))
            .Select(folder => Path.Combine(folder!, ProgramName))
            .FirstOrDefault(File.Exists);
    }

    private string? ChosenInTheApp()
    {
        try
        {
            using var settings = JsonDocument.Parse(File.ReadAllBytes(settingsPath));
            return settings.RootElement is { ValueKind: JsonValueKind.Object } root
                && root.TryGetProperty("playnite", out var playnite)
                && playnite.ValueKind == JsonValueKind.Object
                && playnite.TryGetProperty("folder", out var folder)
                && folder.ValueKind == JsonValueKind.String
                    ? folder.GetString()
                    : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private string? Installed()
    {
        try
        {
            using var entry = user.OpenSubKey(UninstallKey);
            return entry?.GetValue("InstallLocation") as string;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            return null;
        }
    }
}
