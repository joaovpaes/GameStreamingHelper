using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>
/// E37c (ADR 0048, L2): the rules of the Sunrise DS that a machine can read from the laid-out visual tree.
/// Each rule returns one line per element that breaks it (empty = the screen is fine). The tree is laid out but
/// never shown, so "visible" here means "no element up the tree is collapsed or hidden".
/// </summary>
internal static class VisualRules
{
    /// <summary>Smallest touch/click target of the app (px); the overlay asks for 48.</summary>
    public const double MinimumTarget = 44;

    public const double OverlayMinimumTarget = 48;

    /// <summary>Smallest text size of the overlay, read from the sofa (px).</summary>
    public const double OverlayMinimumFont = 18;

    /// <summary>Smallest contrast of a text against what is behind it (WCAG AA).</summary>
    public const double MinimumContrast = 4.5;

    /// <summary>A button, a box or a slider the user points at (its inner parts, like the arrow of a combo box, are not).</summary>
    public static IReadOnlyList<string> SmallTargets(DependencyObject root, double minimum) =>
        [.. Targets(root).Where(c => c.ActualWidth < minimum - 0.5 || c.ActualHeight < minimum - 0.5).Select(Describe)];

    /// <summary>Every target needs a name a screen reader can say.</summary>
    public static IReadOnlyList<string> UnnamedTargets(DependencyObject root) =>
        [.. Targets(root).Where(c => string.IsNullOrWhiteSpace(UIElementAutomationPeer.CreatePeerForElement(c)?.GetName())).Select(Describe)];

    /// <summary>A text is cut when WPF clips it to its box (a text that does not fit its slot, one line or wrapped), when
    /// a box around it cuts its side, or when a one-line text ends in "…" (trimming).</summary>
    public static IReadOnlyList<string> ClippedTexts(DependencyObject root)
    {
        var found = new List<string>();
        foreach (var block in Shown(root).OfType<TextBlock>().Where(b => b.ActualWidth > 0 && b.Text.Length > 0))
        {
            bool cut = LayoutInformation.GetLayoutClip(block) is not null || CutByABoxAround(block);
            if (!cut && block.TextTrimming != TextTrimming.None && block.TextWrapping == TextWrapping.NoWrap)
            {
                var typeface = new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch);
                var text = new FormattedText(block.Text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, block.FontSize, Brushes.Black, 1.0);
                cut = text.WidthIncludingTrailingWhitespace > block.ActualWidth - block.Padding.Left - block.Padding.Right + 1;
            }

            if (cut)
            {
                found.Add(Describe(block));
            }
        }

        return found;
    }

    /// <summary>True when an element up the tree cuts the left or the right side of the text. A horizontal stack gives the
    /// text all the width it asks for, so the text itself is whole and the stack is what gets clipped. The search ends
    /// at a scroll area: what is out of its view can be reached.</summary>
    private static bool CutByABoxAround(TextBlock block)
    {
        var size = new Rect(0, 0, block.ActualWidth, block.ActualHeight);
        for (var parent = VisualTreeHelper.GetParent(block); parent is Visual box and not ScrollContentPresenter; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is FrameworkElement element && LayoutInformation.GetLayoutClip(element) is { } clip)
            {
                var text = block.TransformToAncestor(box).TransformBounds(size);
                if (text.Left < clip.Bounds.Left - 0.5 || text.Right > clip.Bounds.Right + 0.5)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static IReadOnlyList<string> SmallFonts(DependencyObject root, double minimum) =>
        [.. Shown(root).OfType<TextBlock>().Where(b => b.ActualWidth > 0 && b.Text.Length > 0 && b.FontSize < minimum).Select(Describe)];

    /// <summary>A text that does not stand out from what is behind it (WCAG AA). One without a style of the design system takes
    /// the black of Windows, which disappears in the dark theme (D-SITUACAO-PRETA-NO-ESCURO). What is disabled may be faint.</summary>
    public static IReadOnlyList<string> FaintTexts(DependencyObject root) =>
        [.. Shown(root).OfType<TextBlock>()
            .Where(b => b.ActualWidth > 0 && b.Text.Length > 0 && b.IsEnabled && b.Foreground is SolidColorBrush && Contrast(b) < MinimumContrast)
            .Select(b => string.Create(CultureInfo.InvariantCulture, $"{Describe(b)} contrast {Contrast(b):0.0}"))];

    private static double Contrast(TextBlock block)
    {
        var behind = Behind(block);
        double text = Luminance(Over(((SolidColorBrush)block.Foreground).Color, behind));
        double back = Luminance(behind);
        return (Math.Max(text, back) + 0.05) / (Math.Min(text, back) + 0.05);
    }

    /// <summary>The color behind a text: every background up the tree, the see-through ones mixed with what is under them.</summary>
    private static Color Behind(TextBlock text)
    {
        var layers = new Stack<Color>();
        foreach (var color in Backgrounds(text).OfType<SolidColorBrush>().Select(b => b.Color))
        {
            layers.Push(color);
            if (color.A == byte.MaxValue)
            {
                break;
            }
        }

        return layers.Aggregate(Colors.Black, (under, layer) => Over(layer, under));
    }

    /// <summary>What is painted behind an element, the nearest first: the round key of a controller button is a shape drawn
    /// before the letter in the same panel, not a background. A dot or an icon beside the text is not behind it.</summary>
    private static IEnumerable<Brush?> Backgrounds(TextBlock text)
    {
        for (DependencyObject? child = null, at = text; at is not null; child = at, at = VisualTreeHelper.GetParent(at))
        {
            if (at is Panel panel)
            {
                foreach (var shape in panel.Children.OfType<UIElement>().TakeWhile(c => c != child).OfType<Shape>().Where(s => IsUnder(s, text, panel)).Reverse())
                {
                    yield return shape.Fill;
                }

                yield return panel.Background;
            }
            else if (at is Border box)
            {
                yield return box.Background;
            }
        }
    }

    private static bool IsUnder(Shape shape, TextBlock text, Visual panel) =>
        shape.Visibility == Visibility.Visible
        && shape.TransformToAncestor(panel).TransformBounds(new Rect(shape.RenderSize))
            .Contains(text.TransformToAncestor(panel).TransformBounds(new Rect(text.RenderSize)));

    private static Color Over(Color top, Color under)
    {
        double alpha = top.A / 255.0;
        byte Mix(byte a, byte b) => (byte)Math.Round((a * alpha) + (b * (1 - alpha)));
        return Color.FromRgb(Mix(top.R, under.R), Mix(top.G, under.G), Mix(top.B, under.B));
    }

    private static double Luminance(Color color)
    {
        static double Linear(byte value)
        {
            double part = value / 255.0;
            return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));
    }

    /// <summary>Tab must never jump back up the screen: the next stop is not above the previous one unless it starts a new column.
    /// Leaving a list that scrolls, the stop below its edge counts where the focus brings it into view: inside the list.</summary>
    public static IReadOnlyList<string> FocusJumpsBack(FrameworkElement root)
    {
        var stops = Shown(root).OfType<Control>()
            .Where(c => c.IsTabStop && c.Focusable && c.IsEnabled && c.ActualWidth > 0 && c is not (ListBoxItem or ComboBoxItem) && !InsideTarget(c))
            .Select((c, order) => (Control: c, Order: order, Tab: KeyboardNavigation.GetTabIndex(c)))
            .OrderBy(s => s.Tab)
            .ThenBy(s => s.Order)
            .Select(s => (s.Control, Box: s.Control.TransformToAncestor(root).TransformBounds(new Rect(0, 0, s.Control.ActualWidth, s.Control.ActualHeight))))
            .ToList();

        var found = new List<string>();
        for (int i = 1; i < stops.Count; i++)
        {
            var (previous, before) = stops[i - 1];
            var (next, after) = stops[i];
            if (ScrollOf(previous, root) is { } scroll && ScrollOf(next, root) != scroll)
            {
                double edge = scroll.TransformToAncestor(root).TransformBounds(new Rect(0, 0, scroll.ActualWidth, scroll.ActualHeight)).Bottom;
                before.Offset(0, Math.Min(0, edge - before.Bottom));
            }

            if (after.Bottom <= before.Top + 1 && after.Left < before.Right - 1)
            {
                found.Add($"Tab goes up from {Describe(previous)} to {Describe(next)}");
            }
        }

        return found;
    }

    private static ScrollViewer? ScrollOf(DependencyObject element, DependencyObject root)
    {
        for (var up = VisualTreeHelper.GetParent(element); up is not null && up != root; up = VisualTreeHelper.GetParent(up))
        {
            if (up is ScrollViewer scroll)
            {
                return scroll;
            }
        }

        return null;
    }

    public static string Describe(FrameworkElement element)
    {
        string label = element switch
        {
            TextBlock block => block.Text,
            ContentControl { Content: string content } => content,
            _ => string.Empty,
        };
        if (label.Length > 30)
        {
            label = label[..30] + "…";
        }

        string name = string.IsNullOrEmpty(element.Name) ? string.Empty : " #" + element.Name;
        return string.Create(CultureInfo.InvariantCulture, $"{element.GetType().Name}{name} '{label}' {element.ActualWidth:0}x{element.ActualHeight:0}");
    }

    /// <summary>Controls the user points at, shown, not nested in another target.</summary>
    private static IEnumerable<Control> Targets(DependencyObject root) =>
        Shown(root).OfType<Control>().Where(c => IsTargetType(c) && c.ActualWidth > 0 && !InsideTarget(c));

    private static bool IsTargetType(DependencyObject element) =>
        element is ButtonBase or System.Windows.Controls.ComboBox or TextBox or Slider or ListBoxItem
        && element is not (ScrollBar or RepeatButton);

    /// <summary>True when an ancestor is a button, a box or a slider (a list item may hold targets of its own).</summary>
    private static bool InsideTarget(DependencyObject element)
    {
        for (var parent = VisualTreeHelper.GetParent(element); parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent is not ListBoxItem && IsTargetType(parent))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Every element under the root that no ancestor hides (collapsed or hidden).</summary>
    private static IEnumerable<FrameworkElement> Shown(DependencyObject root)
    {
        if (root is UIElement { Visibility: not Visibility.Visible })
        {
            yield break;
        }

        if (root is FrameworkElement element)
        {
            yield return element;
        }

        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            foreach (var child in Shown(VisualTreeHelper.GetChild(root, i)))
            {
                yield return child;
            }
        }
    }
}
