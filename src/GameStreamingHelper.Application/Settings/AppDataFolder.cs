using GameStreamingHelper.Domain;

namespace GameStreamingHelper.Application.Settings;

/// <summary>The folder with everything the app keeps: <c>%LOCALAPPDATA%\GameStreamingHelper</c>. The gate writes there too, and the
/// Playnite extension has its own copy of this name.</summary>
public static class AppDataFolder
{
    public static string Path { get; } = Named(ProductName.Id);

    /// <summary>The folder of the versions with the old name (ADR 0071): only read on the first start.</summary>
    public static string OldPath { get; } = Named(ProductName.OldId);

    /// <summary>A file or folder inside it.</summary>
    public static string In(params ReadOnlySpan<string> parts) => System.IO.Path.Combine([Path, .. parts]);

    private static string Named(string name) =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);
}
