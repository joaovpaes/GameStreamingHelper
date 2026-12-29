using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Protocol;
using Button = System.Windows.Controls.Button;
using Orientation = System.Windows.Controls.Orientation;

namespace GameStreamingHelper.App;

/// <summary>The "Programs" card of the General screen (E21d, docs/adr/0027-instalacao-completa-e-smart-wizard.md): where Playnite, Sunshine,
/// ViGEmBus and RTSS stand, and one button with the next step. <see cref="ComponentRow"/> decides; this only draws.</summary>
public partial class MainWindow
{
    /// <summary>Where a new Sunshine asks for a user and a password, on this PC.</summary>
    internal static readonly Uri SunshinePage = new("https://localhost:47990");

    private readonly Dictionary<ComponentId, ComponentLine> _componentLines = [];

    private void WatchComponents()
    {
        if (_host.Components is { } components)
        {
            components.Changed += () => _host.Fire(
                Dispatcher.InvokeAsync(() =>
                {
                    RefreshComponents();
                    RefreshHealth();
                }).Task,
                "ui",
                "RefreshComponents");
        }
    }

    /// <summary>Reads the PC again, away from the thread of the screen.</summary>
    private void LookAtComponents()
    {
        RefreshComponents();
        if (_host.Components is { } components && ComponentsOn)
        {
            _host.Fire(Task.Run(components.Look), "ui", "LookAtComponents");
        }
    }

    private bool ComponentsOn => _host.Settings.Current.Features.IsEnabled(FeatureCatalog.ComponentsKey);

    private void RefreshComponents()
    {
        if (_host.Components is not { All: { Count: > 0 } all } components || !ComponentsOn)
        {
            ComponentsPanel.Visibility = Visibility.Collapsed;
            return;
        }

        bool busy = components.IsBusy;
        ComponentsPanel.Visibility = Visibility.Visible;
        InstallAllButton.Visibility = all.Count(IsMissing) > 1 ? Visibility.Visible : Visibility.Collapsed;
        InstallAllButton.IsEnabled = !busy;
        foreach (var state in all)
        {
            if (!_componentLines.TryGetValue(state.Id, out var line))
            {
                _componentLines[state.Id] = line = AddComponentLine(state.Id, last: state == all[^1]);
            }

            Show(line, state, ComponentRow.For(state, busy));
        }

        if (IsVisible && GeneralCard.IsVisible)
        {
            // The person is looking at it: no notice about the same programs.
            _host.ComponentWatch?.Seen();
        }
    }

    private void Show(ComponentLine line, ComponentState state, ComponentRow row)
    {
        line.Sentence.Visibility = row.Sentence is null ? Visibility.Collapsed : Visibility.Visible;
        line.Sentence.Text = row.Sentence is null
            ? string.Empty
            : string.Format(
                CultureInfo.CurrentCulture, Text("Component.Row." + row.Sentence), state.Version, ApprovedComponents.Of(state.Id).Version, state.Percent);
        line.Installed.Visibility = row.Installed && row.Action == ComponentAction.None ? Visibility.Visible : Visibility.Collapsed;
        line.Button.Visibility = row.Action == ComponentAction.None ? Visibility.Collapsed : Visibility.Visible;
        line.Button.IsEnabled = row.CanClick;
        if (row.Action != ComponentAction.None)
        {
            string label = Text("Component.Do." + row.Action);
            line.Button.Content = label;
            AutomationProperties.SetName(line.Button, label + " " + Text("Component.Name." + state.Id));
        }
    }

    private ComponentLine AddComponentLine(ComponentId id, bool last)
    {
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(right, Dock.Right);
        right.Children.Add(ComponentChip("Component.License." + id, accent: false));
        var installed = ComponentChip("Component.Installed", accent: true);
        right.Children.Add(installed);
        var button = new Button { Tag = id, Margin = (Thickness)FindResource("Space.Left.3") };
        button.SetResourceReference(StyleProperty, "Button.Secondary");
        button.SetResourceReference(PaddingProperty, "Space.Button");
        button.Click += OnComponent;
        right.Children.Add(button);

        var sentence = new TextBlock { TextWrapping = TextWrapping.Wrap };
        sentence.SetResourceReference(StyleProperty, "Text.Caption");
        AutomationProperties.SetLiveSetting(sentence, AutomationLiveSetting.Polite);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = (Thickness)FindResource("Space.Left.4") };
        texts.Children.Add(StoreText("Text.Strong", "Component.Name." + id));
        texts.Children.Add(StoreText("Text.Caption", "Component.Use." + id));
        texts.Children.Add(sentence);

        var border = new Border { Child = new DockPanel { Children = { ComponentTile(id), right, texts } } };
        border.SetResourceReference(StyleProperty, "Row");
        if (last)
        {
            border.SetResourceReference(Border.PaddingProperty, "Pad.RowLast");
        }

        ComponentsList.Children.Add(border);
        return new ComponentLine(sentence, installed, button);
    }

    private Border ComponentTile(ComponentId id)
    {
        var icon = new Path
        {
            Data = (Geometry)FindResource(id switch
            {
                ComponentId.Playnite => "Icon.Library",
                ComponentId.Sunshine => "Icon.Brightness",
                ComponentId.ViGEmBus => "Icon.Controller",
                _ => "Icon.Gauge",
            }),
        };
        icon.SetResourceReference(Shape.FillProperty, "Brush.Info");
        var canvas = new Canvas { Width = (double)FindResource("Size.Icon"), Height = (double)FindResource("Size.Icon"), Children = { icon } };
        var tile = new Border
        {
            Child = new Viewbox { Width = (double)FindResource("Size.NavIcon"), Height = (double)FindResource("Size.NavIcon"), Child = canvas },
        };
        tile.SetResourceReference(StyleProperty, "Tile.Row");
        DockPanel.SetDock(tile, Dock.Left);
        return tile;
    }

    private Border ComponentChip(string text, bool accent)
    {
        string kind = accent ? ".Accent" : string.Empty;
        var chip = new Border
        {
            Child = StoreText("Text.Chip" + kind, text),
            Margin = (Thickness)FindResource("Space.Left.3"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        chip.SetResourceReference(StyleProperty, "Chip" + kind);
        return chip;
    }

    private void OnComponent(object sender, RoutedEventArgs e) => _host.Fire(OnComponentAsync(sender), "ui", "OnComponent");

    private async Task OnComponentAsync(object sender)
    {
        if (_host.Components is not { } components || sender is not Button { Tag: ComponentId id })
        {
            return;
        }

        switch (ComponentRow.For(components.All.Single(state => state.Id == id), busy: false).Action)
        {
            case ComponentAction.Open:
                _environment.OpenLink(SunshinePage);
                components.Opened(id);
                break;
            case ComponentAction.Download:
                await Task.Run(() => components.DownloadAsync(id, _host.Stopping));
                break;
            default:
                await Task.Run(() => components.InstallAsync([id], _host.Stopping));
                LookAtSunshine();
                break;
        }
    }

    private void OnInstallAll(object sender, RoutedEventArgs e) => _host.Fire(OnInstallAllAsync(), "ui", "OnInstallAll");

    /// <summary>All that is missing at once, so Windows asks for the administrator a single time (P4).</summary>
    private async Task OnInstallAllAsync()
    {
        if (_host.Components is { } components)
        {
            await Task.Run(() => components.InstallAsync([.. components.All.Where(IsMissing).Select(state => state.Id)], _host.Stopping));
            LookAtSunshine();
        }
    }

    private static bool IsMissing(ComponentState state) => state.Standing == ComponentStanding.Missing;

    /// <summary>The parts of a row that change.</summary>
    private sealed record ComponentLine(TextBlock Sentence, Border Installed, Button Button);
}
