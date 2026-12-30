using System.Text.Json;
using GameStreamingHelper.Application.Health;

namespace GameStreamingHelper.Infrastructure.Playnite;

/// <summary>What Playnite wrote about itself (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E22). Only read: these settings
/// belong to the person, who changes them in Playnite (P5).</summary>
public static class PlayniteOwnSettings
{
    /// <summary>The settings, written when its first setup ends.</summary>
    private const string MainFile = "config.json";
    private const string FullScreenFile = "fullscreenConfig.json";

    /// <param name="folder">Where Playnite keeps its data, as the app was told; null for the usual place.</param>
    /// <param name="appData">The application data of the person, where that place is.</param>
    public static PlayniteOwnFacts Read(string? folder, string appData)
    {
        if (folder is not null && !Directory.Exists(folder))
        {
            // A folder that is gone says nothing about the Playnite that is here.
            return new PlayniteOwnFacts(null, null);
        }

        string place = folder ?? Path.Combine(appData, "Playnite");
        string main = Path.Combine(place, MainFile);
        return new PlayniteOwnFacts(
            IsSetUp: File.Exists(main) ? Says(main, "FirstTimeWizardComplete") : false,
            TakesController: Says(Path.Combine(place, FullScreenFile), "EnableGameControllerSupport"));
    }

    /// <summary>Null when it is not said, or could not be read: Playnite may be writing it.</summary>
    private static bool? Says(string path, string name)
    {
        try
        {
            using var settings = JsonDocument.Parse(File.ReadAllBytes(path));
            return settings.RootElement is { ValueKind: JsonValueKind.Object } root && root.TryGetProperty(name, out var value)
                ? value.ValueKind switch
                {
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    _ => null,
                }
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
