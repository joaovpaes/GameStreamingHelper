using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Infrastructure.Display;
using Button = System.Windows.Controls.Button;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace GameStreamingHelper.App;

/// <summary>
/// The screen of the rescue mode (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E13): what was done on the left, what to do
/// now on the right. It only draws a <see cref="RescueScreen"/>; whoever opened it reads the controller.
/// </summary>
public partial class RescueWindow : Window
{
    /// <summary>The screen as the prototype draws it: the design scales from it to the real one.</summary>
    private const double DesignWidth = 1240;
    private const double DesignHeight = 697;
    private const int WmDisplayChange = 0x007E;

    /// <summary>Of the title of a window, in the question: it fits in two lines, with the rest of the question.</summary>
    private const int LongestName = 60;

    private static readonly TimeSpan _spinLoop = TimeSpan.FromSeconds(1);

    private readonly RescueScreen _screen;

    public RescueWindow(RescueScreen screen)
    {
        _screen = screen;
        InitializeComponent();
        SourceInitialized += (_, _) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
        Render();
    }

    /// <summary>Asked with the mouse, a finger or the keyboard.</summary>
    internal event Action<RescueChoice>? Chosen;

    /// <summary>Covers the primary screen, whatever its size and shape.</summary>
    internal void Fit()
    {
        Left = 0;
        Top = 0;
        Width = SystemParameters.PrimaryScreenWidth;
        Height = SystemParameters.PrimaryScreenHeight;
        ScaleTo(Width, Height);
    }

    internal void ScaleTo(double width, double height)
    {
        double scale = Math.Min(width / DesignWidth, height / DesignHeight);
        Root.LayoutTransform = new ScaleTransform(scale, scale);
    }

    internal void Render()
    {
        Eyebrow.Text = this.Words("Rescue.Eyebrow").ToUpper(CultureInfo.CurrentUICulture);
        Heading.Text = this.Words("Rescue.Title." + _screen.Heading);
        Lead.Text = this.Words("Rescue.Lead." + _screen.Heading);

        Lines.Children.Clear();
        foreach (var line in _screen.Lines)
        {
            Lines.Children.Add(Row(line));
        }

        bool isAsking = _screen.Asked is not null || _screen.IsChoosing;
        Question.Visibility = isAsking ? Visibility.Visible : Visibility.Collapsed;
        Question.Text = _screen.Asked is { } asked ? Filled("Rescue.Question.Close", Short(asked.Window.Title)) : this.Words("Rescue.Question.Which");

        Actions.Children.Clear();
        foreach (var choice in _screen.Choices)
        {
            Actions.Children.Add(ButtonOf(choice));
        }

        News.Children.Clear();
        if (!isAsking && _screen.News is { } news)
        {
            News.Children.Add(Row(news));
        }

        Foot.Visibility = _screen.IsWorking ? Visibility.Collapsed : Visibility.Visible;
        ControllerGlyphs.Show(ChooseKey, [GamepadButtons.A], _ => this.Words("Button.A"), compact: true);
        ControllerGlyphs.Show(LeaveKey, [GamepadButtons.B], _ => this.Words("Button.B"), compact: true);
        LeaveText.Text = this.Words(KeyOf(isAsking ? RescueAction.Back : RescueAction.Leave));
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        NavInput? input = e.Key switch
        {
            Key.Up => NavInput.Up,
            Key.Down => NavInput.Down,
            Key.Enter or Key.Space => NavInput.Confirm,
            Key.Escape => NavInput.Back,
            _ => null,
        };
        if (input is { } pressed)
        {
            e.Handled = true;
            Press(pressed);
        }

        base.OnPreviewKeyDown(e);
    }

    /// <summary>One press, of the keyboard or of the controller.</summary>
    internal void Press(NavInput input) => Answer(_screen.Press(input));

    /// <param name="chosen">What was asked of the app; null when only the screen changed.</param>
    private void Answer(RescueChoice? chosen)
    {
        Render();
        if (chosen is not null)
        {
            Chosen?.Invoke(chosen);
        }
    }

    private DockPanel Row(RescueLine line)
    {
        (string? icon, string brush, string style) = line.Status switch
        {
            RescueStatus.Done when line.Notices is { Count: > 0 } => ("Icon.Warning", "Brush.Warn", "Tile.Row.Warn"),
            RescueStatus.Done => ("Icon.Check", "Brush.AccentText", "Tile.Row.Ok"),
            RescueStatus.NothingToDo => ("Icon.Info", "Brush.Info", "Tile.Row"),
            RescueStatus.Failed => ("Icon.Warning", "Brush.Warn", "Tile.Row.Warn"),
            _ => (null, "Brush.TextMute", "Tile.Neutral"),
        };
        var row = Row(icon, brush, style, line.Status == RescueStatus.Working, TitleOf(line), NoteOf(line), out var title);
        if (line.Status is RescueStatus.Waiting or RescueStatus.Skipped)
        {
            title.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextDim");
        }

        return row;
    }

    private DockPanel Row(RescueNews news)
    {
        string key = "Rescue.News." + news.Kind;
        (string? icon, string brush, string style) = news.IsBusy ? (null, string.Empty, "Tile.Neutral")
            : news.IsGood ? ("Icon.Check", "Brush.AccentText", "Tile.Row.Ok")
            : ("Icon.Warning", "Brush.Warn", "Tile.Row.Warn");
        var row = Row(icon, brush, style, news.IsBusy, Filled(key, news.Program), this.Words(key + ".Note"), out var title);
        OneLine(title);
        return row;
    }

    /// <param name="icon">Null for a tile with the ring of the work or, when there is none, with nothing.</param>
    /// <param name="brush">The color of the icon.</param>
    /// <param name="style">The style of the tile.</param>
    /// <param name="isBusy">Whether the ring of the work is there.</param>
    /// <param name="text">What happened.</param>
    /// <param name="noteText">The line below.</param>
    /// <param name="title">The block of <paramref name="text"/>.</param>
    private DockPanel Row(string? icon, string brush, string style, bool isBusy, string text, string noteText, out TextBlock title)
    {
        var tile = RowParts.Tile(this, "Icon.Check");
        if (icon is null)
        {
            tile.Child = isBusy ? Spinner() : null;
            tile.SetResourceReference(StyleProperty, style);
        }
        else
        {
            HealthLook.Show(tile, icon, brush, style);
        }

        title = RowParts.Text("Text.RescueLine");
        title.Text = text;
        var note = RowParts.Text("Text.RescueNote");
        note.Text = noteText;
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = this.Space("Space.Left.4"), Children = { title, note } };
        return new DockPanel { Margin = this.Space("Space.Bottom.4"), Children = { tile, texts } };
    }

    /// <summary>For what has the title of a window in it, which is as long as whoever made the program wants.</summary>
    private static void OneLine(TextBlock block)
    {
        block.TextWrapping = TextWrapping.NoWrap;
        block.TextTrimming = TextTrimming.CharacterEllipsis;
    }

    private static string Short(string name) => name.Length <= LongestName ? name : name[..(LongestName - 1)].TrimEnd() + "…";

    private string Filled(string key, object? value) => string.Format(CultureInfo.CurrentCulture, this.Words(key), value);

    private string TitleOf(RescueLine line) => line.IsOver && line.Note is not null
        ? Found("Rescue.Line", line)
        : this.Words("Rescue.Line." + line.Task);

    /// <summary>Never empty: the lines below would move as each one ends.</summary>
    private string NoteOf(RescueLine line)
    {
        if (line.Notices is { Count: > 0 } notices)
        {
            string notice = notices[0].Render(this.Words);
            return notices.Count == 1 ? notice : notice + " " + string.Format(CultureInfo.CurrentCulture, this.Words("Rescue.MoreNotices"), notices.Count - 1);
        }

        return line.Status switch
        {
            RescueStatus.Waiting => this.Words("Rescue.Note.Waiting"),
            RescueStatus.Working => this.Words("Rescue.Note.Working"),
            RescueStatus.Skipped => this.Words("Rescue.Note.Skipped"),
            _ => Found("Rescue.Note", line),
        };
    }

    /// <summary>Taking too long reads as any other failure, unless there is something else to say about it.</summary>
    private string Found(string kind, RescueLine line)
    {
        string key = $"{kind}.{line.Task}.";
        return TryFindResource(key + line.Note) as string ?? this.Words(key + "Error");
    }

    private Button ButtonOf(RescueChoice choice)
    {
        bool isSelected = choice == _screen.Selected;
        bool isDanger = choice.Action == RescueAction.CloseProgram;
        var tile = RowParts.Tile(this, IconOf(choice.Action));
        tile.SetResourceReference(StyleProperty, isDanger ? "Tile.Row.Danger" : isSelected ? "Tile.Selected" : "Tile.Neutral");
        RowParts.IconOf(tile).SetResourceReference(Shape.FillProperty, isDanger ? "Brush.Danger" : isSelected ? "Brush.OnAccent" : "Brush.TextDim");

        string key = KeyOf(choice.Action);
        var title = RowParts.Text("Text.RescueAction");
        title.Text = this.Words(key);
        var note = RowParts.Text("Text.RescueNote");
        note.Text = NoteOf(choice, key);
        if (choice.Action == RescueAction.ChooseProgram)
        {
            title.Text = choice.Program!.Window.Title;
            OneLine(title);
        }
        else if (choice.Action == RescueAction.ClosePrograms)
        {
            OneLine(note);
        }

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = this.Space("Space.Left.4"), Children = { title, note } };
        var button = new Button { Content = new DockPanel { Children = { tile, texts } }, Focusable = false };
        button.SetResourceReference(StyleProperty, "Button.Rescue");
        Selector.SetIsSelected(button, isSelected);
        AutomationProperties.SetName(button, title.Text);
        button.Click += (_, _) => Answer(_screen.Choose(choice));
        return button;
    }

    private string IconOf(RescueAction action) => action switch
    {
        RescueAction.OpenPlaynite => "Icon.Library",
        RescueAction.ClosePrograms or RescueAction.CloseProgram => "Icon.Power",
        RescueAction.Report => "Icon.Log",
        RescueAction.Back => "Icon.Back",
        RescueAction.Leave when _screen.IsStreamWaiting => "Icon.Tv",
        _ => "Icon.Windows",
    };

    private string NoteOf(RescueChoice choice, string key) => choice.Action switch
    {
        RescueAction.ClosePrograms => _screen.Programs is [var only] ? only.Window.Title : Filled(key + ".Note", _screen.Programs.Count),
        RescueAction.ChooseProgram => this.Words("Rescue.Why." + choice.Program!.Reason),
        _ => this.Words(key + ".Note"),
    };

    private string KeyOf(RescueAction action) =>
        "Rescue.Action." + (action == RescueAction.Leave && !_screen.IsStreamWaiting ? "Close" : action.ToString());

    /// <summary>Still when Windows asks for fewer animations.</summary>
    private static Ellipse Spinner()
    {
        var turn = new RotateTransform();
        var ring = new Ellipse { StrokeDashArray = [18, 6], RenderTransform = turn, RenderTransformOrigin = new System.Windows.Point(0.5, 0.5) };
        ring.SetResourceReference(Shape.StrokeProperty, "Brush.Accent");
        ring.SetResourceReference(Shape.StrokeThicknessProperty, "Line.Width");
        ring.SetResourceReference(WidthProperty, "Size.CurtainMark");
        ring.SetResourceReference(HeightProperty, "Size.CurtainMark");
        if (SystemParameters.ClientAreaAnimation)
        {
            var loop = new DoubleAnimation(0, 360, _spinLoop) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(loop, Math.Max(60, WindowsScreenResolutions.RefreshRate()));
            turn.BeginAnimation(RotateTransform.AngleProperty, loop);
        }

        return ring;
    }

    private nint WndProc(nint hwnd, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == WmDisplayChange)
        {
            // Putting the PC back changes the resolution under this window. The crash guard hears of an error.
            _ = Dispatcher.BeginInvoke(Fit);
        }

        return 0;
    }
}
