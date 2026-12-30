using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Protocol;
using Button = System.Windows.Controls.Button;

namespace GameStreamingHelper.App;

/// <summary>The Health screen (E5c, docs/adr/0027-instalacao-completa-e-smart-wizard.md): one line per thing a stream needs, with a button
/// when there is what to do. <see cref="HealthRule"/> and <see cref="HealthRow"/> decide; this only draws.</summary>
public partial class MainWindow
{
    /// <summary>Where Windows shows its own updates.</summary>
    internal static readonly Uri WindowsUpdatePage = new("ms-settings:windowsupdate");

    private readonly Dictionary<HealthSubject, HealthLine> _healthLines = [];

    private void WatchHealth()
    {
        if (_host.Health is { } health)
        {
            health.Changed += () => _host.Fire(Dispatcher.InvokeAsync(RefreshHealth).Task, "ui", "RefreshHealth");
        }

        // What the person fixed somewhere else shows when they come back.
        Activated += (_, _) =>
        {
            if (HealthCard.IsVisible)
            {
                _host.CheckHealth();
            }
        };
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                _host.Fire(OpenAssistantOnceDrawnAsync(), "ui", "OpenAssistantOnce");
            }
        };
        RefreshHealth();
    }

    /// <summary>The open window of the assistant: another click brings it back to the front.</summary>
    private AssistantWindow? _assistantWindow;

    /// <summary>Once this window is drawn: the other one opens over it.</summary>
    private async Task OpenAssistantOnceDrawnAsync()
    {
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        OpenAssistantOnce();
    }

    internal void OpenAssistantOnce()
    {
        if (_host.OpensAssistantAlone)
        {
            OpenAssistant(isFirstTime: true);
        }
    }

    private void OnRunAssistant(object sender, RoutedEventArgs e) => OpenAssistant(isFirstTime: false);

    private void OpenAssistant(bool isFirstTime)
    {
        if (_assistantWindow is not null)
        {
            _assistantWindow.Activate();
            return;
        }

        if (_host.Assistant is { } assistant)
        {
            assistant.Begin();
            _host.AssistantOpened();
            var window = new AssistantWindow(_host, _environment, assistant, isFirstTime);
            window.Closed += (_, _) =>
            {
                _assistantWindow = null;
                if (window.LeavesTo is { } page)
                {
                    NavList.SelectedItem = NavList.Items.OfType<ListBoxItem>().First(item => item.Tag as string == page);
                }
            };
            _assistantWindow = window;
            _environment.OpenWindow(_assistantWindow, this);
        }
    }

    private void LookAtHealth()
    {
        RefreshHealth();
        _host.CheckHealth();
    }

    private void RefreshHealth()
    {
        bool on = _host.HealthOn;
        NavHealth.Visibility = Shown(on);
        if (_host.Health is not { State: { } state } || !on)
        {
            return;
        }

        int attention = state.Attention.Count;
        HealthBadge.Visibility = Shown(attention > 0);
        HealthBadgeText.Text = attention.ToString(CultureInfo.CurrentCulture);
        string title = attention == 1 ? Text("Health.Attention.One") : string.Format(CultureInfo.CurrentCulture, Text("Health.Attention.Many"), attention);
        AutomationProperties.SetHelpText(NavHealth, attention > 0 ? title : string.Empty);

        ShowHealthCallout(state, title);
        HealthSentence.Text = Text(state.IsWaiting ? "Health.Waiting" : state.Items is null ? "Health.Checking" : "Health.AllRight");
        HealthNews.Visibility = Shown(state.IsWaiting || attention == 0);
        HealthRing.Visibility = Shown(state is { IsWaiting: false, Items: null });
        HealthPanel.Visibility = Shown(state.Items is not null);
        ShowHealthLines(state);
    }

    private void ShowHealthCallout(HealthState state, string title)
    {
        var first = HealthRow.First(state);
        HealthCallout.Visibility = Shown(first is not null);
        if (first is not null)
        {
            HealthCalloutTitle.Text = title;
            HealthCalloutText.Text = Text("Health.Subject." + first.Subject) + ": " + HealthLook.SentenceOf(this, first);
            ShowHealthButton(HealthCalloutButton, first, RowOf(first, state));
        }
    }

    private void ShowHealthLines(HealthState state)
    {
        var items = state.Items ?? [];

        // The same lines are only filled again, so the keyboard stays where it is.
        if (!items.Select(item => item.Subject).SequenceEqual(_healthLines.Keys))
        {
            _healthLines.Clear();
            HealthList.Children.Clear();
            foreach (var item in items)
            {
                _healthLines[item.Subject] = AddHealthLine(item.Subject, first: item == items[0], last: item == items[^1]);
            }
        }

        foreach (var item in items)
        {
            var line = _healthLines[item.Subject];
            var row = RowOf(item, state);
            HealthLook.Show(line.Tile, item.Level);
            line.Sentence.Text = HealthLook.SentenceOf(this, item);
            line.Note.Visibility = Shown(row.Note is not null);
            line.Note.Text = row.Note is null ? string.Empty : NoteOf(row.Note, item.Subject);
            line.Ready.Visibility = Shown(item.Level == HealthLevel.Ok && row.Do is null);
            line.Button.SetResourceReference(StyleProperty, item.Level == HealthLevel.Attention ? "Button.Primary" : "Button.Secondary");
            ShowHealthButton(line.Button, item, row);
        }
    }

    private void ShowHealthButton(Button button, HealthItem item, HealthRow row)
    {
        button.Tag = item with { Fix = row.Fix };
        button.Visibility = Shown(row.Do is not null);
        button.IsEnabled = row.CanClick;
        if (row.Do is not null)
        {
            string label = Text("Health.Do." + row.Do);
            button.Content = label;
            AutomationProperties.SetName(button, label + " " + Text("Health.Subject." + item.Subject));
        }
    }

    private HealthRow RowOf(HealthItem item, HealthState state) => HealthRow.For(
        item, state, ProgramOf(item.Subject), busy: _host.Components?.IsBusy == true || _host.Sunshine?.IsBusy == true);

    private ComponentState? ProgramOf(HealthSubject subject)
    {
        ComponentId? id = subject switch
        {
            HealthSubject.Sunshine => ComponentId.Sunshine,
            HealthSubject.Controller => ComponentId.ViGEmBus,
            HealthSubject.Playnite => ComponentId.Playnite,
            HealthSubject.Rtss => ComponentId.Rtss,
            _ => null,
        };
        return _host.Components?.All.FirstOrDefault(state => state.Id == id);
    }

    private string NoteOf(string key, HealthSubject subject) => ProgramOf(subject) is { } program
        ? string.Format(CultureInfo.CurrentCulture, Text(key), program.Version, ApprovedComponents.Of(program.Id).Version, program.Percent)
        : Text(key);

    private HealthLine AddHealthLine(HealthSubject subject, bool first, bool last)
    {
        var tile = RowParts.Tile(this, "Icon.Info");
        var ready = RowParts.Chip(this, "Health.Ok", accent: true);
        var button = new Button { VerticalAlignment = VerticalAlignment.Center, Margin = (Thickness)FindResource("Space.Left.4") };
        button.SetResourceReference(PaddingProperty, "Space.Button");
        button.Click += OnHealthFix;
        DockPanel.SetDock(ready, Dock.Right);
        DockPanel.SetDock(button, Dock.Right);

        var sentence = new TextBlock { TextWrapping = TextWrapping.Wrap };
        sentence.SetResourceReference(StyleProperty, "Text.Caption");
        var note = new TextBlock { TextWrapping = TextWrapping.Wrap };
        note.SetResourceReference(StyleProperty, "Text.Caption");
        note.SetResourceReference(TextBlock.ForegroundProperty, "Brush.Text");
        AutomationProperties.SetLiveSetting(note, AutomationLiveSetting.Polite);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = (Thickness)FindResource("Space.Left.4") };
        texts.Children.Add(RowParts.Text("Text.Strong", "Health.Subject." + subject));
        texts.Children.Add(sentence);
        texts.Children.Add(note);

        var border = new Border { Child = new DockPanel { Children = { tile, ready, button, texts } } };
        border.SetResourceReference(StyleProperty, "Row");
        if (first)
        {
            border.SetResourceReference(Border.PaddingProperty, "Pad.RowFirst");
            border.BorderThickness = default;
        }
        else if (last)
        {
            border.SetResourceReference(Border.PaddingProperty, "Pad.RowLast");
        }

        HealthList.Children.Add(border);
        return new HealthLine(tile, sentence, note, ready, button);
    }

    private void OnHealthFix(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: HealthItem item } || _host.Health is not { } health)
        {
            return;
        }

        switch (item.Fix)
        {
            case HealthFix.OpenSunshinePage:
                _environment.OpenLink(SunshinePage);
                _host.Components?.Opened(ComponentId.Sunshine);
                break;
            case HealthFix.OpenWindowsUpdate:
                _environment.OpenLink(WindowsUpdatePage);
                break;
            case HealthFix.SetUpSunshine:
                ShowGeneral();
                SunshinePanel.BringIntoView();
                break;
            default:
                _host.Fire(Task.Run(() => health.FixAsync(item, _host.Stopping)), "ui", "OnHealthFix");
                break;
        }
    }

    /// <summary>The parts of a line that change.</summary>
    private sealed record HealthLine(Border Tile, TextBlock Sentence, TextBlock Note, Border Ready, Button Button);
}
