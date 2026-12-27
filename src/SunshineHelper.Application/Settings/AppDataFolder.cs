using SunshineHelper.Domain;

namespace SunshineHelper.Application.Settings;

/// <summary>The folder with everything the app keeps: <c>%LOCALAPPDATA%\SunshineHelper</c>. The gate writes there too, and the
/// Playnite extension has its own copy of this name.</summary>
public static class AppDataFolder
{
    public static string Path { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ProductName.Id);

    /// <summary>A file or folder inside it.</summary>
    public static string In(params ReadOnlySpan<string> parts) => System.IO.Path.Combine([Path, .. parts]);
}
