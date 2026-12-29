using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GameStreamingHelper.Application.Health;

namespace GameStreamingHelper.App;

/// <summary>How something found on the PC looks and reads, in the Health screen (E5c) and in the first step of the assistant (E5d).</summary>
internal static class HealthLook
{
    /// <summary>The icon and the color of the level, which the sentence beside it also says.</summary>
    public static void Show(Border tile, HealthLevel level)
    {
        (string icon, string brush, string style) = level switch
        {
            HealthLevel.Ok => ("Icon.Check", "Brush.AccentText", "Tile.Row.Ok"),
            HealthLevel.Attention => ("Icon.Warning", "Brush.Warn", "Tile.Row.Warn"),
            _ => ("Icon.Info", "Brush.Info", "Tile.Row"),
        };
        Show(tile, icon, brush, style);
    }

    public static void Show(Border tile, string icon, string brush, string style)
    {
        var path = RowParts.IconOf(tile);
        path.Data = (Geometry)tile.FindResource(icon);
        path.SetResourceReference(Shape.FillProperty, brush);
        tile.SetResourceReference(FrameworkElement.StyleProperty, style);
    }

    /// <summary>A version or a name that could not be read leaves the sentence that does without it.</summary>
    public static string SentenceOf(FrameworkElement owner, HealthItem item)
    {
        string key = "Health.Finding." + item.Finding;
        return item.Detail is null && owner.TryFindResource(key + ".Plain") is string plain
            ? plain
            : string.Format(CultureInfo.CurrentCulture, owner.Words(key), item.Detail);
    }
}
