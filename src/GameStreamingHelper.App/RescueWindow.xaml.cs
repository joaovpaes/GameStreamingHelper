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
    internal event Action<RescueAction>? Chosen;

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

        Actions.Children.Clear();
        foreach (var action in _screen.Actions)
        {
            Actions.Children.Add(ButtonOf(action));
        }

        Foot.Visibility = _screen.IsWorking ? Visibility.Collapsed : Visibility.Visible;
        ControllerGlyphs.Show(ChooseKey, [GamepadButtons.A], _ => this.Words("Button.A"), compact: true);
        ControllerGlyphs.Show(LeaveKey, [GamepadButtons.B], _ => this.Words("Button.B"), compact: true);
        LeaveText.Text = this.Words(KeyOf(RescueAction.Leave));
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
    internal void Press(NavInput input)
    {
        if (_screen.Press(input) is { } chosen)
        {
            Chosen?.Invoke(chosen);
        }
        else
        {
            Render();
        }
    }

    private DockPanel Row(RescueLine line)
    {
        var tile = RowParts.Tile(this, "Icon.Check");
        (string? icon, string brush, string style) = line.Status switch
        {
            RescueStatus.Done when line.Notices is { Count: > 0 } => ("Icon.Warning", "Brush.Warn", "Tile.Row.Warn"),
            RescueStatus.Done => ("Icon.Check", "Brush.AccentText", "Tile.Row.Ok"),
            RescueStatus.NothingToDo => ("Icon.Info", "Brush.Info", "Tile.Row"),
            RescueStatus.Failed => ("Icon.Warning", "Brush.Warn", "Tile.Row.Warn"),
            _ => (null, "Brush.TextMute", "Tile.Neutral"),
        };
        if (icon is null)
        {
            tile.Child = line.Status == RescueStatus.Working ? Spinner() : null;
            tile.SetResourceReference(StyleProperty, style);
        }
        else
        {
            HealthLook.Show(tile, icon, brush, style);
        }

        var title = RowParts.Text("Text.RescueLine");
        title.Text = TitleOf(line);
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = this.Space("Space.Left.4"), Children = { title } };
        var note = RowParts.Text("Text.RescueNote");
        note.Text = NoteOf(line);
        texts.Children.Add(note);
        if (line.Status is RescueStatus.Waiting or RescueStatus.Skipped)
        {
            title.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextDim");
        }

        return new DockPanel { Margin = this.Space("Space.Bottom.4"), Children = { tile, texts } };
    }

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

    private Button ButtonOf(RescueAction action)
    {
        bool isSelected = action == _screen.Selected;
        var tile = RowParts.Tile(this, action switch { RescueAction.OpenPlaynite => "Icon.Library", _ => _screen.IsStreamWaiting ? "Icon.Tv" : "Icon.Power" });
        tile.SetResourceReference(StyleProperty, isSelected ? "Tile.Selected" : "Tile.Neutral");
        RowParts.IconOf(tile).SetResourceReference(Shape.FillProperty, isSelected ? "Brush.OnAccent" : "Brush.TextDim");

        string key = KeyOf(action);
        var texts = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = this.Space("Space.Left.4"),
            Children = { RowParts.Text("Text.RescueAction", key), RowParts.Text("Text.RescueNote", key + ".Note") },
        };
        var button = new Button { Content = new DockPanel { Children = { tile, texts } }, Focusable = false };
        button.SetResourceReference(StyleProperty, "Button.Rescue");
        Selector.SetIsSelected(button, isSelected);
        AutomationProperties.SetName(button, this.Words(key));
        button.Click += (_, _) => Chosen?.Invoke(action);
        return button;
    }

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
