using GameStreamingHelper.Application.Playnite;

namespace GameStreamingHelper.Infrastructure.Playnite;

/// <summary>The extension of Playnite that came with the app, in the folder next to it.</summary>
public static class PlayniteExtensionFiles
{
    public static PlayniteExtensionService Service() =>
        new(new FilePlayniteFiles(), Path.Combine(AppContext.BaseDirectory, "playnite-extension", PlayniteExtensionService.FolderName));
}
