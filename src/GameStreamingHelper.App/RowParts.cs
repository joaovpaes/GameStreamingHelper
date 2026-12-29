using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.App;

/// <summary>What the rows of the cards and of the assistant are made of, by the styles of the design system.</summary>
internal static class RowParts
{
    /// <summary>The UI string, or its own key when it is missing.</summary>
    public static string Words(this FrameworkElement owner, string key) => owner.TryFindResource(key) as string ?? key;

    public static Thickness Space(this FrameworkElement owner, string key) => (Thickness)owner.FindResource(key);

    /// <param name="style">The style of the text.</param>
    /// <param name="text">The UI string; it follows the language of the app.</param>
    public static TextBlock Text(string style, string text)
    {
        var block = Text(style);
        block.SetResourceReference(TextBlock.TextProperty, text);
        return block;
    }

    /// <summary>One whose text is put together by whoever asked for it.</summary>
    public static TextBlock Text(string style)
    {
        var block = new TextBlock { TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(FrameworkElement.StyleProperty, style);
        return block;
    }

    public static Border Chip(FrameworkElement owner, string text, bool accent)
    {
        string kind = accent ? ".Accent" : string.Empty;
        var chip = new Border { Child = Text("Text.Chip" + kind, text), Margin = owner.Space("Space.Left.3"), VerticalAlignment = VerticalAlignment.Center };
        chip.SetResourceReference(FrameworkElement.StyleProperty, "Chip" + kind);
        return chip;
    }

    /// <summary>An icon in its square, at the start of a row. The icon is <see cref="IconOf(Border)"/>.</summary>
    public static Border Tile(FrameworkElement owner, string icon)
    {
        var tile = new Border { Child = Icon(owner, icon, "Brush.Info") };
        tile.SetResourceReference(FrameworkElement.StyleProperty, "Tile.Row");
        DockPanel.SetDock(tile, Dock.Left);
        return tile;
    }

    public static Viewbox Icon(FrameworkElement owner, string icon, string brush)
    {
        double size = (double)owner.FindResource("Size.Icon");
        double shown = (double)owner.FindResource("Size.NavIcon");
        var path = new Path { Data = (Geometry)owner.FindResource(icon) };
        path.SetResourceReference(Shape.FillProperty, brush);
        return new Viewbox { Width = shown, Height = shown, Child = new Canvas { Width = size, Height = size, Children = { path } } };
    }

    public static Path IconOf(Border tile) => (Path)((Canvas)((Viewbox)tile.Child).Child).Children[0];

    public static string IconOf(ComponentId id) => id switch
    {
        ComponentId.Playnite => "Icon.Library",
        ComponentId.Sunshine => "Icon.Brightness",
        ComponentId.ViGEmBus => "Icon.Controller",
        _ => "Icon.Gauge",
    };
}
