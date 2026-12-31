using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using GameStreamingHelper.Domain;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.App;

/// <summary>What the rows of the cards and of the assistant are made of, by the styles of the design system.</summary>
internal static class RowParts
{
    /// <summary>The UI string, or its own key when it is missing.</summary>
    public static string Words(this FrameworkElement owner, string key) => owner.TryFindResource(key) as string ?? key;

    /// <summary>A page of the wiki, which has one per language (E36).</summary>
    /// <param name="owner">Where the strings are looked up.</param>
    /// <param name="key">The UI string with the name of the page.</param>
    public static Uri WikiPage(this FrameworkElement owner, string key) => new(ProductName.RepositoryUrl + "/wiki/" + owner.Words(key));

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

    /// <summary>A text with what is between asterisks in bold. The same text is not written again: a screen reader would repeat it.</summary>
    public static void Write(this TextBlock block, string text)
    {
        if (text.Equals(block.Tag))
        {
            return;
        }

        block.Tag = text;
        string[] parts = text.Split('*');
        if (parts.Length == 1)
        {
            block.Text = text;
            return;
        }

        block.Inlines.Clear();
        for (int i = 0; i < parts.Length; i++)
        {
            var run = new Run(parts[i]);
            block.Inlines.Add(i % 2 == 0 ? run : new Bold(run));
        }
    }

    /// <param name="owner">Where it goes.</param>
    /// <param name="text">The UI string.</param>
    /// <param name="accent">In green.</param>
    /// <param name="icon">Before the text; null leaves it out.</param>
    public static Border Chip(FrameworkElement owner, string text, bool accent, string? icon = null)
    {
        string kind = accent ? ".Accent" : string.Empty;
        UIElement content = Text("Text.Chip" + kind, text);
        if (icon is not null)
        {
            var sign = Icon(owner, icon, accent ? "Brush.AccentText" : "Brush.TextDim", "Size.ChipIcon");
            sign.Margin = owner.Space("Space.ChipIcon");
            content = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Children = { sign, content } };
        }

        var chip = new Border { Child = content, Margin = owner.Space("Space.Left.3"), VerticalAlignment = VerticalAlignment.Center };
        chip.SetResourceReference(FrameworkElement.StyleProperty, "Chip" + kind);
        return chip;
    }

    /// <summary>The name of a group of rows, in capitals; a screen reader says it as it is written.</summary>
    public static TextBlock Group(FrameworkElement owner, string text)
    {
        string name = owner.Words(text);
        var title = Text("Text.Group");
        title.Text = name.ToUpper(CultureInfo.CurrentCulture);
        AutomationProperties.SetName(title, name);
        return title;
    }

    /// <summary>An icon in its square, at the start of a row. The icon is <see cref="IconOf(Border)"/>.</summary>
    public static Border Tile(FrameworkElement owner, string icon)
    {
        var tile = new Border { Child = Icon(owner, icon, "Brush.Info") };
        tile.SetResourceReference(FrameworkElement.StyleProperty, "Tile.Row");
        DockPanel.SetDock(tile, Dock.Left);
        return tile;
    }

    public static Viewbox Icon(FrameworkElement owner, string icon, string brush, string shownSize = "Size.NavIcon")
    {
        double size = (double)owner.FindResource("Size.Icon");
        double shown = (double)owner.FindResource(shownSize);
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
