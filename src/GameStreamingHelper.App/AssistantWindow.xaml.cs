using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Protocol;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Orientation = System.Windows.Controls.Orientation;

namespace GameStreamingHelper.App;

/// <summary>The assistant that sets the PC up (E5d and E5f, docs/adr/0027-instalacao-completa-e-smart-wizard.md): one step at a time, and nothing changes
/// before "Apply". <see cref="SetupAssistant"/> decides; this only draws.</summary>
public partial class AssistantWindow : Window
{
    private static readonly SetupStep[] _steps = Enum.GetValues<SetupStep>();

    private readonly AppHost _host;
    private readonly IMainWindowEnvironment _environment;
    private readonly SetupAssistant _assistant;

    /// <summary>The lines of "Apply" on the screen, by their task.</summary>
    private readonly Dictionary<string, ApplyLine> _lines = [];

    /// <summary>What the body was drawn from: the same is not drawn again, so the keyboard stays where it is.</summary>
    private (SetupStep Step, SetupPlan? Plan)? _drawn;

    internal AssistantWindow(AppHost host, IMainWindowEnvironment environment, SetupAssistant assistant)
    {
        _host = host;
        _environment = environment;
        _assistant = assistant;
        InitializeComponent();

        _assistant.Changed += OnAssistantChanged;
        Closed += (_, _) => _assistant.Changed -= OnAssistantChanged;
        Loaded += (_, _) => Look();
        Refresh();
    }

    private void OnAssistantChanged() => _host.Fire(Dispatcher.InvokeAsync(Refresh).Task, "ui", "RefreshAssistant");

    private void Look() => _host.Fire(Task.Run(() => _assistant.LookAsync(_host.Stopping)), "ui", "LookForAssistant");

    private void Refresh()
    {
        var state = _assistant.State;
        if (_drawn != (state.Step, state.Plan))
        {
            if (_drawn?.Step != state.Step)
            {
                DrawSteps(state.Step);
                BodyScroll.ScrollToTop();
            }

            _drawn = (state.Step, state.Plan);
            Body.Children.Clear();
            _lines.Clear();
            DrawBody(state);
        }

        string step = "Assistant." + state.Step + HowItWent(state);
        BodyTitle.Text = this.Words(step + ".Title");
        BodyLead.Text = this.Words(
            state.IsWaiting ? "Assistant.Waiting"
            : state.Plan is null || (state.Step == SetupStep.Detect && state.IsLooking) ? "Assistant.Looking"
            : state.Step == SetupStep.Propose && state.Plan.Of(new SetupChoice()).Count == 0 ? "Assistant.Propose.Nothing"
            : step + ".Lead");
        FootText.Text = this.Words(step + ".Foot");
        ShowLines(state);
        GuideCallout.Visibility = Shown(state.Step == SetupStep.Detect);
        AdministratorCallout.Visibility = Shown(state.Step == SetupStep.Propose && state.Work?.NeedsAdministrator == true);
        AgainButton.Visibility = Shown(state.Step == SetupStep.Detect);
        AgainButton.IsEnabled = !state.IsLooking;
        BackButton.Visibility = Shown(state.CanGoBack);
        GoOnButton.IsEnabled = state.CanGoOn || state.CanApply || IsTheEnd(state);
        GoOnButton.Content =
            state.Step < SetupStep.Propose ? this.Words("Assistant.GoOn")
            : !state.CanApply ? this.Words("Assistant.Finish")
            : state.Work!.Count == 1 ? this.Words("SunshineSetup.Apply.One")
            : string.Format(CultureInfo.CurrentCulture, this.Words("SunshineSetup.Apply.Many"), state.Work.Count);
    }

    /// <summary>The button only closes the window: everything was done, or there is nothing chosen.</summary>
    private static bool IsTheEnd(SetupState state) =>
        state.IsApplied || (state is { Step: SetupStep.Propose, IsLooking: false, IsWaiting: false, Plan: not null } && !state.CanApply);

    /// <summary>The end of the UI strings of the step: how "Apply" ended.</summary>
    private static string HowItWent(SetupState state) =>
        !state.IsApplied ? string.Empty
        : state.Lines!.Any(line => line.Status is SetupLineStatus.Failed or SetupLineStatus.Skipped) ? ".Left"
        : ".Done";

    private void ShowLines(SetupState state)
    {
        Track.Visibility = Shown(state.Lines is not null);
        if (state.Lines is not { } lines)
        {
            return;
        }

        double share = SetupLine.PercentOf(lines) / 100d;
        if (IsLoaded && SystemParameters.ClientAreaAnimation)
        {
            var move = new DoubleAnimation(share, (Duration)FindResource("Motion.Screen"));
            Progress.BeginAnimation(ScaleTransform.ScaleXProperty, move);
        }
        else
        {
            Progress.ScaleX = share;
        }

        foreach (var line in lines)
        {
            if (!_lines.TryGetValue(line.Task, out var shown))
            {
                _lines[line.Task] = shown = AddLine(line.Task, first: line == lines[0]);
            }

            (string icon, string brush, string style) = line.Status switch
            {
                SetupLineStatus.Done => ("Icon.Check", "Brush.AccentText", "Tile.Row.Ok"),
                SetupLineStatus.Failed => ("Icon.Warning", "Brush.Warn", "Tile.Row.Warn"),
                SetupLineStatus.Working => ("Icon.Play", "Brush.Info", "Tile.Row"),
                SetupLineStatus.Undone => ("Icon.History", "Brush.Info", "Tile.Row"),
                _ => ("Icon.HalfCircle", "Brush.TextDim", "Tile.Row"),
            };
            HealthLook.Show(shown.Tile, icon, brush, style);
            shown.Sentence.Text = line.Program is { } program && line.Note is { } note
                ? string.Format(CultureInfo.CurrentCulture, this.Words(note), program.Version, ApprovedComponents.Of(program.Id).Version, program.Percent)
                : this.Words(line.Note ?? "Assistant.Line." + line.Status);
            shown.Undo.Visibility = Shown(line is { Task: SetupLine.Sunshine, Status: SetupLineStatus.Done } && _assistant.CanUndoSunshine);
        }
    }

    private ApplyLine AddLine(string task, bool first)
    {
        var tile = RowParts.Tile(this, "Icon.HalfCircle");
        var undo = new Button { VerticalAlignment = VerticalAlignment.Center, Margin = this.Space("Space.Left.4") };
        undo.SetResourceReference(StyleProperty, "Button.Secondary");
        undo.SetResourceReference(PaddingProperty, "Space.Button");
        undo.SetResourceReference(ContentProperty, "SunshineSetup.Undo");
        undo.Click += (_, _) => _host.Fire(Task.Run(() => _assistant.UndoSunshineAsync(_host.Stopping)), "ui", "UndoFromAssistant");
        DockPanel.SetDock(undo, Dock.Right);
        var sentence = RowParts.Text("Text.Caption");
        AddRow(new DockPanel { Children = { tile, undo, Texts(RowParts.Text("Text.Strong", "Assistant.Task." + task), sentence) } }, first);
        return new ApplyLine(tile, sentence, undo);
    }

    private void DrawSteps(SetupStep now)
    {
        StepChipText.Text = string.Format(CultureInfo.CurrentCulture, this.Words("Assistant.StepOf"), (int)now + 1, _steps.Length);
        StepsBar.Children.Clear();
        StepsBar.ColumnDefinitions.Clear();
        foreach (var step in _steps)
        {
            string kind = step < now ? ".Done" : step == now ? ".Now" : string.Empty;
            string name = this.Words("Assistant.Step." + step);
            var number = RowParts.Text("Text.Step" + kind);
            number.Text = ((int)step + 1).ToString(CultureInfo.CurrentCulture);
            var mark = new Border { Child = step < now ? RowParts.Icon(this, "Icon.Check", "Brush.OnWarn") : number };
            mark.SetResourceReference(StyleProperty, "Step" + kind);
            var title = RowParts.Text("Text.StepName" + kind);
            title.Text = name;
            AutomationProperties.SetName(title, kind.Length == 0 ? name : string.Format(CultureInfo.CurrentCulture, this.Words("Assistant.Step" + kind), name));
            AddToSteps(new StackPanel { Orientation = Orientation.Horizontal, Children = { mark, title } }, GridLength.Auto);
            if (step != _steps[^1])
            {
                var bar = new System.Windows.Shapes.Rectangle();
                bar.SetResourceReference(StyleProperty, step < now ? "Step.Bar.Done" : "Step.Bar");
                AddToSteps(bar, new GridLength(1, GridUnitType.Star));
            }
        }
    }

    private void AddToSteps(UIElement part, GridLength width)
    {
        Grid.SetColumn(part, StepsBar.ColumnDefinitions.Count);
        StepsBar.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        StepsBar.Children.Add(part);
    }

    private void DrawBody(SetupState state)
    {
        if (state is not { Plan: { } plan, Items: { } items })
        {
            return;
        }

        switch (state.Step)
        {
            case SetupStep.Detect:
                foreach (var item in items)
                {
                    AddFound(item, first: item == items[0]);
                }

                break;
            case SetupStep.Components:
                AddPieces("Assistant.Required", plan.Pieces.Where(piece => piece.IsRequired), state.Choice);
                AddPieces("Assistant.Recommended", plan.Pieces.Where(piece => !piece.IsRequired), state.Choice);
                break;
            case SetupStep.Propose:
                AddChanges(plan, state.Choice ?? new SetupChoice());
                break;
        }
    }

    private void AddFound(HealthItem item, bool first)
    {
        var tile = RowParts.Tile(this, "Icon.Info");
        HealthLook.Show(tile, item.Level);
        var sentence = RowParts.Text("Text.Caption");
        sentence.Text = HealthLook.SentenceOf(this, item);
        AddRow(new DockPanel { Children = { tile, Texts(RowParts.Text("Text.Strong", "Health.Subject." + item.Subject), sentence) } }, first);
    }

    private void AddRow(UIElement content, bool first)
    {
        var row = new Border { Child = content };
        row.SetResourceReference(StyleProperty, "Row");
        if (first)
        {
            row.SetResourceReference(Border.PaddingProperty, "Pad.RowFirst");
            row.BorderThickness = default;
        }

        Body.Children.Add(row);
    }

    private void AddPieces(string group, IEnumerable<SetupPiece> pieces, SetupChoice? choice)
    {
        AddGroup(group);
        foreach (var piece in pieces)
        {
            var toggle = new CheckBox
            {
                IsChecked = piece.Work != SetupPieceWork.None && (piece.IsLocked || (choice ?? new SetupChoice()).Pieces.HasFlag(piece.Id)),
                IsEnabled = !piece.IsLocked,
                Visibility = piece.Work == SetupPieceWork.None ? Visibility.Hidden : Visibility.Visible,
                VerticalAlignment = VerticalAlignment.Center,
            };
            toggle.SetResourceReference(AutomationProperties.NameProperty, NameOf(piece));
            toggle.Checked += (_, _) => _assistant.Choose(now => now with { Pieces = now.Pieces | piece.Id });
            toggle.Unchecked += (_, _) => _assistant.Choose(now => now with { Pieces = now.Pieces & ~piece.Id });
            DockPanel.SetDock(toggle, Dock.Left);

            var chips = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(chips, Dock.Right);
            chips.Children.Add(RowParts.Chip(this, piece.Program is { } program ? "Component.License." + program.Id : "Assistant.Extension.License", accent: false));
            if (piece.Work != SetupPieceWork.None || piece.IsThere)
            {
                chips.Children.Add(RowParts.Chip(this, "Assistant.Work." + piece.Work, accent: true));
            }

            var texts = Texts(
                RowParts.Text("Text.Strong", NameOf(piece)),
                RowParts.Text("Text.Caption", piece.Program is null ? "Assistant.Extension.Use" : "Component.Use." + piece.Program.Id));
            if (NoteOf(piece) is { } note)
            {
                var more = RowParts.Text("Text.Caption");
                more.Text = note;
                texts.Children.Add(more);
            }

            var tile = RowParts.Tile(this, piece.Program is null ? "Icon.Wand" : RowParts.IconOf(piece.Program.Id));
            tile.Margin = this.Space("Space.Left.4");
            AddBoxed(new DockPanel { Children = { toggle, tile, chips, texts } });
        }
    }

    /// <summary>Why the app would not touch it, or what to know before it does.</summary>
    private string? NoteOf(SetupPiece piece) => piece switch
    {
        { Id: SetupPieces.Playnite, Work: SetupPieceWork.Install } => this.Words("Assistant.PortablePlaynite"),
        { Program: { } program } => ComponentRow.For(program, busy: false).Sentence is { } sentence
            ? string.Format(CultureInfo.CurrentCulture, this.Words("Component.Row." + sentence), program.Version, ApprovedComponents.Of(program.Id).Version, program.Percent)
            : null,
        { IsThere: false, Extension: { } found } => this.Words("Health.Finding." + found),
        _ => null,
    };

    private void AddChanges(SetupPlan plan, SetupChoice choice)
    {
        // The switches of the programs were in the step before.
        var pieces = plan.Of(choice).Pieces;
        if (pieces.Count > 0)
        {
            AddGroup("Component.Title");
            foreach (var piece in pieces)
            {
                var line = SunshineChangeRow.Line(
                    this,
                    this.Words(NameOf(piece)),
                    Before(piece.Program?.Version ?? this.Words("Assistant." + (piece.IsThere ? "OldVersion" : "NotInstalled"))),
                    After(piece.Program is { } program ? ApprovedComponents.Of(program.Id).Version : this.Words("Assistant.Installed")));
                line.Margin = default; // alone in its box, unlike under a switch
                AddBoxed(line);
            }
        }

        if (plan.Sunshine.Changes.Count > 0)
        {
            AddGroup("Component.Name.Sunshine");
            foreach (var part in SunshineSetupContract.EachPart)
            {
                if (plan.Sunshine.Of(part) is { Count: > 0 } changes)
                {
                    AddBoxed(SunshineChangeRow.Of(this, part, changes, choice.Parts.HasFlag(part), (moved, isChosen) =>
                        _assistant.Choose(now => now with { Parts = isChosen ? now.Parts | moved : now.Parts & ~moved })));
                }
            }
        }

        if (plan.Settings.Count > 0)
        {
            AddGroup("App.Title");
            foreach (var setting in plan.Settings)
            {
                AddSetting(setting, choice.Settings.HasFlag(setting));
            }
        }
    }

    private void AddSetting(SetupSettings setting, bool isChosen)
    {
        string text = "Assistant.Setting." + setting;
        var toggle = new CheckBox { IsChecked = isChosen };
        toggle.SetResourceReference(ContentControl.ContentProperty, text);
        toggle.Checked += (_, _) => _assistant.Choose(now => now with { Settings = now.Settings | setting });
        toggle.Unchecked += (_, _) => _assistant.Choose(now => now with { Settings = now.Settings & ~setting });
        AddBoxed(new StackPanel
        {
            Children =
            {
                toggle,
                RowParts.Text("Text.Caption", text + ".Hint"),
                SunshineChangeRow.Line(this, this.Words(text + ".Name"), Before(this.Words(text + ".Before")), After(this.Words(text + ".After"))),
            },
        });
    }

    private TextBlock Before(string value) => SunshineChangeRow.Value(this, "Text.Diff.Before", "SunshineSetup.Before", [value], elevated: false);

    private TextBlock After(string value) => SunshineChangeRow.Value(this, "Text.Diff.After", "SunshineSetup.After", [value], elevated: false);

    private void AddGroup(string text)
    {
        var title = RowParts.Text("Text.Label", text);
        title.Margin = Body.Children.Count == 0 ? this.Space("Space.Bottom.2") : this.Space("Space.Group");
        Body.Children.Add(title);
    }

    private void AddBoxed(UIElement content)
    {
        var row = new Border { Child = content };
        row.SetResourceReference(StyleProperty, "Row.Boxed");
        Body.Children.Add(row);
    }

    private StackPanel Texts(params UIElement[] lines)
    {
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = this.Space("Space.Left.4") };
        foreach (var line in lines)
        {
            texts.Children.Add(line);
        }

        return texts;
    }

    private static string NameOf(SetupPiece piece) => piece.Program is { } program ? "Component.Name." + program.Id : "Assistant.Extension";

    private static Visibility Shown(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;

    private void OnAgain(object sender, RoutedEventArgs e) => Look();

    private void OnBack(object sender, RoutedEventArgs e)
    {
        _assistant.GoBack();
        if (_assistant.State.Plan is null)
        {
            Look();
        }
    }

    private void OnGoOn(object sender, RoutedEventArgs e)
    {
        if (_assistant.State.CanApply)
        {
            _host.Fire(Task.Run(() => _assistant.ApplyAsync(_host.Stopping)), "ui", "ApplyFromAssistant");
        }
        else if (IsTheEnd(_assistant.State))
        {
            Close();
        }
        else
        {
            _assistant.GoOn();
        }
    }

    private void OnOpenGuide(object sender, RoutedEventArgs e)
    {
        try
        {
            _environment.OpenLink(MainWindow.TuningGuide);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            GuideText.Text = string.Format(CultureInfo.CurrentCulture, this.Words("General.Tuning.OpenFailed"), MainWindow.TuningGuide);
        }
    }

    /// <summary>The parts of a line of "Apply" that change.</summary>
    private sealed record ApplyLine(Border Tile, TextBlock Sentence, Button Undo);
}
