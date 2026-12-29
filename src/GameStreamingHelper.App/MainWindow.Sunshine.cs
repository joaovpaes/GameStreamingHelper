using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Protocol;
using CheckBox = System.Windows.Controls.CheckBox;

namespace GameStreamingHelper.App;

/// <summary>The "Sunshine settings" card of the General screen (E52c, docs/adr/0027-instalacao-completa-e-smart-wizard.md): what would change,
/// before and after, one button to do it and one to take it back. <see cref="SunshineSetupService"/> decides; this only draws.</summary>
public partial class MainWindow
{
    /// <summary>What the person left chosen.</summary>
    private SunshineParts _sunshineParts = SunshineParts.All;

    /// <summary>The state the rows were drawn from: the same one is not drawn again, so the keyboard stays where it is.</summary>
    private IReadOnlyList<SunshineChange>? _sunshineDrawn;

    private void WatchSunshine()
    {
        if (_host.Sunshine is { } sunshine)
        {
            sunshine.Changed += () => _host.Fire(Dispatcher.InvokeAsync(RefreshSunshine).Task, "ui", "RefreshSunshine");
        }
    }

    private void LookAtSunshine()
    {
        RefreshSunshine();
        _host.LookAtSunshine();
    }

    private void RefreshSunshine()
    {
        if (_host.Sunshine is not { State: { } state } sunshine || !_host.Settings.Current.Features.IsEnabled(FeatureCatalog.SunshineSetupKey))
        {
            SunshinePanel.Visibility = Visibility.Collapsed;
            return;
        }

        bool busy = sunshine.IsBusy;
        bool changes = state.Changes.Count > 0;
        SunshinePanel.Visibility = Visibility.Visible;
        SunshineReadyChip.Visibility = Shown(state is { Standing: SunshineStanding.Ready, Note: SunshineNote.None });
        SunshineSentence.Text = Text("SunshineSetup.Standing." + state.Standing);
        SunshineNoteText.Visibility = Shown(state.Note != SunshineNote.None);
        SunshineNoteText.Text = state.Note == SunshineNote.None ? string.Empty : Text("SunshineSetup.Note." + state.Note);
        if (!ReferenceEquals(_sunshineDrawn, state.Changes))
        {
            _sunshineDrawn = state.Changes;
            DrawSunshineChanges(state);
        }

        SunshineChanges.Visibility = Shown(changes);
        SunshineChanges.IsEnabled = !busy;
        SunshineCallout.Visibility = Shown(changes);
        SunshineFoot.Visibility = Shown(changes || state.CanUndo || state.Answer is not null);
        SunshineAnswerText.Text = sunshine.IsChanging ? Text("SunshineSetup.Busy")
            : state.Answer is { } answer ? Text("SunshineSetup.Answer." + answer)
            : changes ? Text("SunshineSetup.Choose")
            : string.Empty;
        UndoSunshineButton.Visibility = Shown(state.CanUndo);
        UndoSunshineButton.IsEnabled = !busy;
        ApplySunshineButton.Visibility = Shown(changes);
        RefreshSunshineApply(state, busy);
    }

    private void RefreshSunshineApply(SunshineSetupState state, bool busy)
    {
        int chosen = state.Of(_sunshineParts).Count;
        ApplySunshineButton.IsEnabled = !busy && chosen > 0;
        ApplySunshineButton.Content = chosen switch
        {
            0 => Text("SunshineSetup.Apply"),
            1 => Text("SunshineSetup.Apply.One"),
            _ => string.Format(CultureInfo.CurrentCulture, Text("SunshineSetup.Apply.Many"), chosen),
        };
    }

    private void DrawSunshineChanges(SunshineSetupState state)
    {
        SunshineChanges.Children.Clear();
        foreach (var part in SunshineSetupContract.EachPart)
        {
            if (state.Of(part) is { Count: > 0 } changes)
            {
                SunshineChanges.Children.Add(SunshinePartRow(part, changes));
            }
        }
    }

    private Border SunshinePartRow(SunshineParts part, IReadOnlyList<SunshineChange> changes)
    {
        var choice = new CheckBox { Tag = part, IsChecked = _sunshineParts.HasFlag(part) };
        choice.SetResourceReference(ContentControl.ContentProperty, "SunshineSetup.Part." + part);
        choice.Checked += OnSunshinePart;
        choice.Unchecked += OnSunshinePart;

        var row = new StackPanel { Children = { choice, StoreText("Text.Caption", "SunshineSetup.Part." + part + ".Hint") } };
        foreach (var change in changes)
        {
            row.Children.Add(SunshineChangeLine(change));
        }

        var border = new Border { Child = row };
        border.SetResourceReference(StyleProperty, "Row");
        return border;
    }

    /// <summary>One changed value: what it is, how it was, how it will be.</summary>
    private Grid SunshineChangeLine(SunshineChange change)
    {
        var name = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = SunshineNameOf(change) };
        name.SetResourceReference(StyleProperty, "Text.Caption");
        var before = SunshineValue("Text.Diff.Before", "SunshineSetup.Before", SunshineValueOf(change, change.Before), change.UndoBefore, change.WasElevated);
        var after = SunshineValue("Text.Diff.After", "SunshineSetup.After", SunshineValueOf(change, change.After), change.UndoAfter, elevated: false);
        var arrow = new TextBlock { Text = "›", Margin = (Thickness)FindResource("Space.Inline") };
        arrow.SetResourceReference(StyleProperty, "Text.Caption");

        var line = new Grid { Margin = (Thickness)FindResource("Space.Top.3") };
        UIElement[] parts = [name, before, arrow, after];
        for (int column = 0; column < parts.Length; column++)
        {
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = parts[column] == arrow ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(parts[column], column);
            line.Children.Add(parts[column]);
        }

        return line;
    }

    private string SunshineNameOf(SunshineChange change) => change switch
    {
        { Kind: SunshineChangeKind.Option } => Text("SunshineSetup.Option." + change.Name),
        { Name: null } => Text("SunshineSetup.Change.AllApps"),
        _ => string.Format(CultureInfo.CurrentCulture, Text("SunshineSetup.Change." + change.Kind), change.Name),
    };

    /// <summary>A value of an option says what it means, when the word alone does not.</summary>
    private string? SunshineValueOf(SunshineChange change, string? value) =>
        change.Kind != SunshineChangeKind.Option ? value
        : value is null ? Text("SunshineSetup.Default")
        : TryFindResource($"SunshineSetup.Value.{change.Name}.{value}") as string ?? value;

    private TextBlock SunshineValue(string style, string spoken, string? value, string? undo, bool elevated)
    {
        string[] lines = [.. new[] { value, undo }.OfType<string>().Where(line => line.Length > 0)];
        string text = lines.Length == 0 ? Text("SunshineSetup.None") : string.Join(Environment.NewLine, lines);
        if (elevated)
        {
            text += Environment.NewLine + Text("SunshineSetup.Elevated");
        }

        var block = new TextBlock { Text = text };
        block.SetResourceReference(StyleProperty, style);
        AutomationProperties.SetName(block, string.Format(CultureInfo.CurrentCulture, Text(spoken), text));
        return block;
    }

    private void OnSunshinePart(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { Tag: SunshineParts part } choice && _host.Sunshine is { State: { } state } sunshine)
        {
            _sunshineParts = choice.IsChecked == true ? _sunshineParts | part : _sunshineParts & ~part;
            RefreshSunshineApply(state, sunshine.IsBusy);
        }
    }

    private void OnApplySunshine(object sender, RoutedEventArgs e) =>
        _host.Fire(AskSunshineAsync(sunshine => sunshine.ApplyAsync(_sunshineParts, _host.Stopping)), "ui", "OnApplySunshine");

    private void OnUndoSunshine(object sender, RoutedEventArgs e) =>
        _host.Fire(AskSunshineAsync(sunshine => sunshine.UndoAsync(_host.Stopping)), "ui", "OnUndoSunshine");

    private async Task AskSunshineAsync(Func<SunshineSetupService, Task> ask)
    {
        if (_host.Sunshine is { } sunshine)
        {
            await Task.Run(() => ask(sunshine));
            _host.CheckHealth();
        }
    }

    private static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
}
