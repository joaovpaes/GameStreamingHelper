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
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Protocol;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Orientation = System.Windows.Controls.Orientation;

namespace GameStreamingHelper.App;

/// <summary>The assistant that sets the PC up (E5d, E5f and E5g, docs/adr/0027-instalacao-completa-e-smart-wizard.md): one step at a time, and nothing changes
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
    private (SetupStep Step, SetupPlan? Plan, bool IsOver, IReadOnlyList<HealthItem>? Items)? _drawn;

    /// <param name="host">The app.</param>
    /// <param name="environment">What is outside of it.</param>
    /// <param name="assistant">What this shows.</param>
    /// <param name="isFirstTime">It opened by itself.</param>
    internal AssistantWindow(AppHost host, IMainWindowEnvironment environment, SetupAssistant assistant, bool isFirstTime = false)
    {
        _host = host;
        _environment = environment;
        _assistant = assistant;
        InitializeComponent();
        Subtitle.SetResourceReference(TextBlock.TextProperty, isFirstTime ? "Assistant.Subtitle.First" : "Assistant.Subtitle");

        _assistant.Changed += OnAssistantChanged;
        Closed += (_, _) => _assistant.Changed -= OnAssistantChanged;
        Loaded += (_, _) => Look();
        Activated += (_, _) => _host.Fire(Task.Run(() => _assistant.LookAgainAsync(_host.Stopping)), "ui", "LookAgainForAssistant");
        Refresh();
    }

    /// <summary>The page of the main window to show once this one is closed; null leaves it as it is.</summary>
    internal string? LeavesTo { get; private set; }

    private void OnAssistantChanged() => _host.Fire(Dispatcher.InvokeAsync(Refresh).Task, "ui", "RefreshAssistant");

    private void Look() => _host.Fire(Task.Run(() => _assistant.LookAsync(_host.Stopping)), "ui", "LookForAssistant");

    private void Refresh()
    {
        var state = _assistant.State;
        if (_drawn != (state.Step, state.Plan, state.IsOver, state.Items))
        {
            if (_drawn?.Step != state.Step || state.IsOver)
            {
                DrawSteps(state.Step, state.IsOver);
                BodyScroll.ScrollToTop();
            }

            _drawn = (state.Step, state.Plan, state.IsOver, state.Items);
            Body.Children.Clear();
            _lines.Clear();
            DrawBody(state);
        }

        string step = "Assistant." + (state.IsOver ? "End" : state.Step) + HowItWent(state);
        BodyTitle.Text = this.Words(step + ".Title");
        BodyTitle.TextAlignment = BodyLead.TextAlignment = state.IsOver ? TextAlignment.Center : TextAlignment.Left;
        bool isLooking = !state.IsWaiting && (state.Plan is null || (state.Step == SetupStep.Detect && state.IsLooking));
        LookingRing.Visibility = Shown(isLooking);
        string lead = this.Words(
            state.IsWaiting ? "Assistant.Waiting"
            : isLooking ? "Assistant.Looking"
            : state.Step == SetupStep.Propose && state.Plan!.Of(new SetupChoice()).Count == 0 ? "Assistant.Propose.Nothing"
            : step + ".Lead");
        BodyLead.Write(state is { IsOver: true, RescueName: { } rescue }
            ? lead + " " + string.Format(CultureInfo.CurrentCulture, this.Words("Assistant.End.Rescue"), rescue)
            : lead);
        EndMark.Visibility = Shown(state.IsOver && !NeedsThePerson(state));
        LeftList.Visibility = Shown(LeftList.Children.Count > 0);
        FootText.Text = this.Words(step + ".Foot");
        ShowLines(state);
        ShowTrial(state);
        GuideCallout.Visibility = Shown(state.Step == SetupStep.Detect || state.IsOver);
        AdministratorCallout.Visibility = Shown(state.Step == SetupStep.Propose && state.Work?.NeedsAdministrator == true);
        AgainButton.Visibility = Shown(state.Step == SetupStep.Detect);
        AgainButton.IsEnabled = !state.IsLooking;
        BackButton.Visibility = Shown(state.CanGoBack);
        GoOnButton.IsEnabled = state.CanDoNext;
        GoOnButton.Content = state.Next switch
        {
            SetupNext.Apply when state.Work!.Count > 1 =>
                string.Format(CultureInfo.CurrentCulture, this.Words("SunshineSetup.Apply.Many"), state.Work.Count),
            SetupNext.Apply => this.Words("SunshineSetup.Apply.One"),
            SetupNext.Finish => this.Words("Assistant.Finish"),
            SetupNext.Leave => this.Words(state.Left.Count > 0 ? "Assistant.Leave.Health" : "Assistant.Leave.Panel"),
            _ => this.Words("Assistant.GoOn"),
        };
    }

    /// <summary>The end of the UI strings of the step: how "Apply", or all of it, ended.</summary>
    private static string HowItWent(SetupState state) =>
        state.IsOver ? (NeedsThePerson(state) ? ".Left" : ".Ready")
        : !state.IsApplied ? string.Empty
        : state.Lines!.Any(line => line.Status is SetupLineStatus.Failed or SetupLineStatus.Skipped) ? ".Left"
        : ".Done";

    private static bool NeedsThePerson(SetupState state) => state.Left.Count > 0 || state.IsSunshineNew;

    private void ShowLines(SetupState state)
    {
        Track.Visibility = Shown(state is { Step: SetupStep.Apply, Lines: not null });
        if (state is not { Step: SetupStep.Apply, Lines: { } lines })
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

    private void ShowTrial(SetupState state)
    {
        TrialCard.Visibility = Shown(state is { Step: SetupStep.Check, IsOver: false });
        if (TrialCard.Visibility != Visibility.Visible)
        {
            return;
        }

        string trial = "Assistant.Trial." + (state is { Trial: SetupTrial.Ready, TrialSize: null } ? SetupTrial.NoOtherSize : state.Trial);
        TrialTitle.Text = this.Words(trial);
        TrialText.Text = string.Format(CultureInfo.CurrentCulture, this.Words(trial + ".Text"), state.TrialSize?.Width, state.TrialSize?.Height, state.SecondsLeft);

        bool hadKeyboard = TrialButtons.IsKeyboardFocusWithin;
        bool asks = state.Trial == SetupTrial.Back;
        SkipButton.Visibility = Shown(state.Trial == SetupTrial.Ready);
        TryButton.Visibility = Shown(!asks && !state.IsTrying && state.Trial != SetupTrial.NotBack && state.TrialSize is not null);
        TryButton.Content = this.Words(state.Trial == SetupTrial.Ready ? "Assistant.Trial.Try" : "Assistant.Trial.Again");
        StopButton.Visibility = Shown(state.IsTrying);
        NotSeenButton.Visibility = SeenButton.Visibility = Shown(asks);
        if (hadKeyboard)
        {
            // The button pressed is gone: the keyboard goes to the one that took its place.
            TrialButtons.Children.OfType<Button>().LastOrDefault(button => button.Visibility == Visibility.Visible)?.Focus();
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

    private void DrawSteps(SetupStep now, bool isOver)
    {
        StepChipText.Text = string.Format(CultureInfo.CurrentCulture, this.Words("Assistant.StepOf"), (int)now + 1, _steps.Length);
        StepsBar.Children.Clear();
        StepsBar.ColumnDefinitions.Clear();
        foreach (var step in _steps)
        {
            string kind = step < now || isOver ? ".Done" : step == now ? ".Now" : string.Empty;
            string name = this.Words("Assistant.Step." + step);
            var number = RowParts.Text("Text.Step" + kind);
            number.Text = ((int)step + 1).ToString(CultureInfo.CurrentCulture);
            var mark = new Border { Child = step < now || isOver ? RowParts.Icon(this, "Icon.Check", "Brush.OnWarn") : number };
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
        LeftList.Children.Clear();
        if (state.IsOver)
        {
            DrawEnd(state);
            return;
        }

        if (state is not { Plan: { } plan, Items: { } items })
        {
            return;
        }

        switch (state.Step)
        {
            case SetupStep.Detect:
                foreach (var item in items)
                {
                    AddRow(Found(item), first: item == items[0]);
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

    /// <summary>What still needs the person, and what makes Playnite nicer.</summary>
    private void DrawEnd(SetupState state)
    {
        GuideTitle.SetResourceReference(TextBlock.TextProperty, NeedsThePerson(state) ? "Assistant.End.Tuning.Later" : "Assistant.End.Tuning");
        GuideText.SetResourceReference(TextBlock.TextProperty, "Assistant.End.Tuning.Text");
        GuideButton.SetResourceReference(ContentProperty, "Assistant.End.Tuning.Open");
        if (state.IsSunshineNew)
        {
            AddLeft(WithButton(
                Tip("Icon.Brightness", "Assistant.End.Sunshine"), "Health.Do.OpenPage", text => OpenPage(MainWindow.SunshinePage, text, "Assistant.OpenFailed")));
        }

        foreach (var item in state.Left)
        {
            // The others are fixed in the Health screen, where the main button leads.
            AddLeft(item.Fix == HealthFix.OpenPlaynite
                ? WithButton(Found(item), "Health.Do.OpenPlaynite", text => _host.Fire(OpenPlayniteAsync(item, text), "ui", "OpenPlayniteFromAssistant"))
                : Found(item));
        }

        AddPair(Tip("Icon.Library", "Assistant.End.Libraries"), Tip("Icon.Download", "Assistant.End.Covers"));
        AddPair(
            WithButton(
                Tip("Icon.Palette", "Assistant.End.Theme"),
                "Assistant.End.Theme.Open",
                text => OpenPage(MainWindow.SolarisInPlaynite, text, "Assistant.End.Theme.OpenFailed")),
            Tip("Icon.Controller", "Assistant.End.Extensions"));

        var failed = RowParts.Text("Text.Caption");
        failed.Visibility = Visibility.Collapsed;
        var guide = new Button { HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
        guide.SetResourceReference(StyleProperty, "Button.Link");
        guide.SetResourceReference(AutomationProperties.NameProperty, "Assistant.End.PlayniteGuide");
        var label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.TextProperty, "Assistant.End.PlayniteGuide");
        var next = RowParts.Icon(this, "Icon.Next", "Brush.AccentText", "Size.NextIcon");
        next.Margin = this.Space("Space.Left.2");
        guide.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { label, next } };
        guide.Click += (_, _) => OpenPage(this.WikiPage(MainWindow.PlayniteGuide), failed, "Assistant.OpenFailed");
        Body.Children.Add(guide);
        Body.Children.Add(failed);
    }

    private async Task OpenPlayniteAsync(HealthItem item, TextBlock answer)
    {
        if (_host.Health is not { } health)
        {
            return;
        }

        await Task.Run(() => health.FixAsync(item, _host.Stopping));
        if (health.State is { Answer: not HealthAnswer.None and var said } state && state.Answered == item.Subject)
        {
            answer.Text = this.Words("Health.Answer." + said);
        }
    }

    /// <param name="row">What <see cref="Tip"/> or <see cref="Found"/> made.</param>
    /// <param name="label">The UI string of the button.</param>
    /// <param name="click">What it does, with the sentence of the row, where it can say how it went.</param>
    private DockPanel WithButton(DockPanel row, string label, Action<TextBlock> click)
    {
        var sentence = row.Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().Last();
        var button = new Button { VerticalAlignment = VerticalAlignment.Center, Margin = this.Space("Space.Left.4") };
        button.SetResourceReference(StyleProperty, "Button.Secondary");
        button.SetResourceReference(PaddingProperty, "Space.Button");
        button.SetResourceReference(ContentProperty, label);
        button.Click += (_, _) => click(sentence);
        DockPanel.SetDock(button, Dock.Right);
        row.Children.Insert(1, button); // before the texts, which take the room that is left
        return row;
    }

    /// <summary>Two boxes side by side, as tall as each other.</summary>
    private void AddPair(UIElement left, UIElement right)
    {
        var pair = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                new ColumnDefinition { Width = new GridLength(this.Space("Space.Left.2").Left) },
                new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
            },
            Children = { Boxed(left), Boxed(right) },
        };
        Grid.SetColumn(pair.Children[1], 2);
        Body.Children.Add(pair);
    }

    private void AddLeft(UIElement content) => LeftList.Children.Add(Boxed(content));

    private DockPanel Tip(string icon, string text) => new()
    {
        Children = { RowParts.Tile(this, icon), Texts(RowParts.Text("Text.Strong", text), RowParts.Text("Text.Caption", text + ".Text")) },
    };

    private DockPanel Found(HealthItem item)
    {
        var tile = RowParts.Tile(this, "Icon.Info");
        HealthLook.Show(tile, item.Level);
        var sentence = RowParts.Text("Text.Caption");
        sentence.Text = HealthLook.SentenceOf(this, item);
        return new DockPanel { Children = { tile, Texts(RowParts.Text("Text.Strong", "Health.Subject." + item.Subject), sentence) } };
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
                Margin = this.Space("Space.Toggle.Row"),
            };
            toggle.SetResourceReference(AutomationProperties.NameProperty, NameOf(piece));
            toggle.Checked += (_, _) => _assistant.Choose(now => now with { Pieces = now.Pieces | piece.Id });
            toggle.Unchecked += (_, _) => _assistant.Choose(now => now with { Pieces = now.Pieces & ~piece.Id });
            DockPanel.SetDock(toggle, Dock.Left);

            var chips = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(chips, Dock.Right);
            chips.Children.Add(RowParts.Chip(this, piece.Program is { } program ? "Component.License." + program.Id : "Assistant.Extension.License", accent: false));
            chips.Children.Add(RowParts.Chip(this, piece.Program is { } from ? "Component.Origin." + from.Id : "Assistant.Extension.Origin", accent: false));
            bool isReady = piece is { Work: SetupPieceWork.None, IsThere: true };
            if (isReady || piece.Work != SetupPieceWork.None)
            {
                chips.Children.Add(RowParts.Chip(this, "Assistant.Work." + piece.Work, accent: true, isReady ? "Icon.Check" : "Icon.Download"));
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

            string icon = piece.Program is null ? "Icon.Wand" : RowParts.IconOf(piece.Program.Id);
            var tile = RowParts.Tile(this, icon);
            if (isReady)
            {
                HealthLook.Show(tile, icon, "Brush.AccentText", "Tile.Row.Ok");
            }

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
                AddBoxed(SunshineChangeRow.Line(
                    this,
                    this.Words(NameOf(piece)),
                    Before(piece.Program?.Version ?? this.Words("Assistant." + (piece.IsThere ? "OldVersion" : "NotInstalled"))),
                    After(piece.Program is { } program ? ApprovedComponents.Of(program.Id).Version : this.Words("Assistant.Installed")),
                    isAlone: true));
            }
        }

        if (plan.Sunshine.Changes.Count > 0)
        {
            AddGroup("Component.Name.Sunshine");
            var covers = CoversOf(plan, choice);
            foreach (var part in SunshineSetupContract.EachPart)
            {
                if (plan.Sunshine.Of(part) is { Count: > 0 } changes)
                {
                    AddBoxed(SunshineChangeRow.Of(this, part, changes, choice.Parts.HasFlag(part), (moved, isChosen) =>
                    {
                        _assistant.Choose(now => now with { Parts = isChosen ? now.Parts | moved : now.Parts & ~moved });
                        covers.Draw(NewIn(plan), _assistant.State.Choice!.Parts);
                    }));
                }
            }

            Body.Children.Add(covers);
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

    /// <summary>Only of the applications it is going to make: the others are in the card of the General screen.</summary>
    private static SunshineCoveredApp[] NewIn(SetupPlan plan) => [.. (plan.Sunshine.Apps ?? []).Where(app => app.IsNew)];

    private CoverPicker CoversOf(SetupPlan plan, SetupChoice choice)
    {
        CoverPicker covers = null!;
        covers = new CoverPicker(this, _host.Sunshine!, task => _host.Fire(task, "ui", "TakeCoverInAssistant"), (application, cover) =>
        {
            _assistant.Choose(now => now with { Parts = (now.Parts & ~application) | cover });

            // Back from the window that chooses a file, the assistant looks again and may have drawn another one.
            if (!Body.Children.Contains(covers))
            {
                _drawn = null;
                Refresh();
            }
        })
        {
            Margin = this.Space("Space.Top.4"),
        };
        covers.Draw(NewIn(plan), choice.Parts);
        return covers;
    }

    private void AddSetting(SetupSettings setting, bool isChosen)
    {
        string text = "Assistant.Setting." + setting;
        var toggle = new CheckBox { IsChecked = isChosen };
        toggle.SetResourceReference(ContentControl.ContentProperty, text);
        SunshineChangeRow.AsTitle(toggle);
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
        var title = RowParts.Group(this, text);
        title.Margin = Body.Children.Count == 0 ? this.Space("Space.Bottom.2") : this.Space("Space.Group");
        Body.Children.Add(title);
    }

    private void AddBoxed(UIElement content) => Body.Children.Add(Boxed(content));

    private static Border Boxed(UIElement content)
    {
        var box = new Border { Child = content };
        box.SetResourceReference(StyleProperty, "Row.Boxed");
        return box;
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
        switch (_assistant.State.Next)
        {
            case SetupNext.Apply:
                _host.Fire(Task.Run(() => _assistant.ApplyAsync(_host.Stopping)), "ui", "ApplyFromAssistant");
                break;
            case SetupNext.Finish:
                OnFinish(sender, e);
                break;
            case SetupNext.Leave:
                LeavesTo = _assistant.State.Left.Count > 0 ? "Health" : "Panel";
                Close();
                break;
            default:
                _assistant.GoOn();
                break;
        }
    }

    private void OnTry(object sender, RoutedEventArgs e) =>
        _host.Fire(Task.Run(() => _assistant.TryScreenAsync(_host.Stopping)), "ui", "TryScreenFromAssistant");

    private void OnStopTrial(object sender, RoutedEventArgs e) => _host.Fire(_assistant.StopTrialAsync(), "ui", "StopTrialFromAssistant");

    private void OnNotSeen(object sender, RoutedEventArgs e) => _assistant.SayNotSeen();

    private void OnFinish(object sender, RoutedEventArgs e) =>
        _host.Fire(Task.Run(() => _assistant.FinishAsync(_host.Stopping)), "ui", "FinishAssistant");

    private void OnOpenGuide(object sender, RoutedEventArgs e) => OpenPage(this.WikiPage(MainWindow.TuningGuide), GuideText, "General.Tuning.OpenFailed");

    /// <param name="page">What to open in the browser.</param>
    /// <param name="answer">Where to say that it did not open.</param>
    /// <param name="failed">The UI string of that, with the address in {0}.</param>
    private void OpenPage(Uri page, TextBlock answer, string failed)
    {
        try
        {
            _environment.OpenLink(page);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            answer.Text = string.Format(CultureInfo.CurrentCulture, this.Words(failed), page);
            answer.Visibility = Visibility.Visible;
        }
    }

    /// <summary>The parts of a line of "Apply" that change.</summary>
    private sealed record ApplyLine(Border Tile, TextBlock Sentence, Button Undo);
}
