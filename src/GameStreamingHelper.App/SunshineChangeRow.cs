using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using GameStreamingHelper.Protocol;
using CheckBox = System.Windows.Controls.CheckBox;

namespace GameStreamingHelper.App;

/// <summary>One part of the change in Sunshine, before and after, with its switch: in the card of the General screen (E52c) and in the
/// assistant (E5d).</summary>
internal static class SunshineChangeRow
{
    /// <param name="owner">Where it goes.</param>
    /// <param name="part">The part.</param>
    /// <param name="changes">What changes in it.</param>
    /// <param name="isChosen">How the switch starts.</param>
    /// <param name="choose">Told when the person moves the switch.</param>
    public static StackPanel Of(
        FrameworkElement owner, SunshineParts part, IReadOnlyList<SunshineChange> changes, bool isChosen, Action<SunshineParts, bool> choose)
    {
        var choice = new CheckBox { Tag = part, IsChecked = isChosen };
        AsTitle(choice);
        choice.SetResourceReference(ContentControl.ContentProperty, "SunshineSetup.Part." + part);
        choice.Checked += (_, _) => choose(part, true);
        choice.Unchecked += (_, _) => choose(part, false);

        var row = new StackPanel { Children = { choice, RowParts.Text("Text.Caption", "SunshineSetup.Part." + part + ".Hint") } };
        foreach (var change in changes)
        {
            row.Children.Add(Line(
                owner,
                NameOf(owner, change),
                Value(owner, "Text.Diff.Before", "SunshineSetup.Before", [ValueOf(owner, change, change.Before), change.UndoBefore], change.WasElevated),
                Value(owner, "Text.Diff.After", "SunshineSetup.After", [ValueOf(owner, change, change.After), change.UndoAfter], elevated: false)));
        }

        return row;
    }

    /// <summary>The switch is the title of its row.</summary>
    public static void AsTitle(CheckBox choice)
    {
        choice.FontWeight = FontWeights.SemiBold;
        choice.SetResourceReference(FrameworkElement.MarginProperty, "Space.Toggle.Title");
    }

    /// <summary>What it is, how it was, how it will be.</summary>
    /// <param name="owner">Where it goes.</param>
    /// <param name="name">What it is.</param>
    /// <param name="before">How it was.</param>
    /// <param name="after">How it will be.</param>
    /// <param name="isAlone">There is no switch above it: its name is the title of the row.</param>
    public static Grid Line(FrameworkElement owner, string name, TextBlock before, TextBlock after, bool isAlone = false)
    {
        var title = RowParts.Text(isAlone ? "Text.Strong" : "Text.Caption");
        title.Text = name;
        var arrow = RowParts.Icon(owner, "Icon.Next", "Brush.TextDim", "Size.NextIcon");
        arrow.Margin = owner.Space("Space.Inline");
        title.VerticalAlignment = before.VerticalAlignment = arrow.VerticalAlignment = after.VerticalAlignment = VerticalAlignment.Center;

        var line = new Grid { Margin = isAlone ? default : owner.Space("Space.Top.3") };
        UIElement[] parts = [title, before, arrow, after];
        for (int column = 0; column < parts.Length; column++)
        {
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = parts[column] == arrow ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(parts[column], column);
            line.Children.Add(parts[column]);
        }

        return line;
    }

    /// <param name="owner">Where it goes.</param>
    /// <param name="style">Of the old value, or of the new one.</param>
    /// <param name="spoken">The UI string a screen reader says, with the value in it.</param>
    /// <param name="values">One per line; none is "(none)".</param>
    /// <param name="elevated">It ran as administrator.</param>
    public static TextBlock Value(FrameworkElement owner, string style, string spoken, IEnumerable<string?> values, bool elevated)
    {
        string[] lines = [.. values.OfType<string>().Where(line => line.Length > 0)];
        string text = lines.Length == 0 ? owner.Words("SunshineSetup.None") : string.Join(Environment.NewLine, lines);
        if (elevated)
        {
            text += Environment.NewLine + owner.Words("SunshineSetup.Elevated");
        }

        var block = new TextBlock { Text = text };
        block.SetResourceReference(FrameworkElement.StyleProperty, style);
        AutomationProperties.SetName(block, string.Format(CultureInfo.CurrentCulture, owner.Words(spoken), text));
        return block;
    }

    private static string NameOf(FrameworkElement owner, SunshineChange change) => change switch
    {
        { Kind: SunshineChangeKind.Option } => owner.Words("SunshineSetup.Option." + change.Name),
        { Name: null } => owner.Words("SunshineSetup.Change.AllApps"),
        _ => string.Format(CultureInfo.CurrentCulture, owner.Words("SunshineSetup.Change." + change.Kind), change.Name),
    };

    /// <summary>A value of an option says what it means, when the word alone does not.</summary>
    private static string? ValueOf(FrameworkElement owner, SunshineChange change, string? value) =>
        change.Kind != SunshineChangeKind.Option ? value
        : value is null ? owner.Words("SunshineSetup.Default")
        : owner.TryFindResource($"SunshineSetup.Value.{change.Name}.{value}") as string ?? value;
}
