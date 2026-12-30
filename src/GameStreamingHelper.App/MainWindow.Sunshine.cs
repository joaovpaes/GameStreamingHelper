using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.App;

/// <summary>The "Sunshine settings" card of the General screen (E52c, docs/adr/0027-instalacao-completa-e-smart-wizard.md): what would change,
/// before and after, one button to do it and one to take it back. <see cref="SunshineSetupService"/> decides; this only draws.</summary>
public partial class MainWindow
{
    /// <summary>What the person left chosen.</summary>
    private SunshineParts _sunshineParts = SunshineParts.All;

    /// <summary>The state the rows were drawn from: the same one is not drawn again, so the keyboard stays where it is.</summary>
    private IReadOnlyList<SunshineChange>? _sunshineDrawn;

    private CoverPicker? _covers;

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
        SunshineChanges.IsEnabled = SunshineCoversPlace.IsEnabled = !busy;
        SunshineCoversPlace.Content = _covers ??= new CoverPicker(this, sunshine, task => _host.Fire(task, "ui", "TakeCover"), OnCover) { Margin = this.Space("Space.Top.6") };
        _covers.Draw(state.Apps ?? [], _sunshineParts);
        changes |= state.CountOf(_sunshineParts) > 0;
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
        int chosen = state.CountOf(_sunshineParts);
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
                var row = new Border { Child = SunshineChangeRow.Of(this, part, changes, _sunshineParts.HasFlag(part), OnSunshinePart) };
                row.SetResourceReference(StyleProperty, "Row");
                SunshineChanges.Children.Add(row);
            }
        }
    }

    private void OnSunshinePart(SunshineParts part, bool isChosen)
    {
        if (_host.Sunshine is { State: { } state } sunshine)
        {
            _sunshineParts = isChosen ? _sunshineParts | part : _sunshineParts & ~part;
            _covers?.Draw(state.Apps ?? [], _sunshineParts);
            RefreshSunshineApply(state, sunshine.IsBusy);
        }
    }

    private void OnCover(SunshineParts application, SunshineParts cover)
    {
        _sunshineParts = (_sunshineParts & ~application) | cover;
        RefreshSunshine();
    }

    private void OnApplySunshine(object sender, RoutedEventArgs e) =>
        _host.Fire(AskSunshineAsync(sunshine => sunshine.ApplyAsync(_sunshineParts, _host.Stopping)), "ui", "OnApplySunshine");

    private void OnUndoSunshine(object sender, RoutedEventArgs e)
    {
        // Undone, a cover left chosen would look like something still to apply.
        _sunshineParts &= ~SunshineCovers.All;
        _covers?.Reset();
        _host.Fire(AskSunshineAsync(sunshine => sunshine.UndoAsync(_host.Stopping)), "ui", "OnUndoSunshine");
    }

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
