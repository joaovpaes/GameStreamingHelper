using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Infrastructure.Sunshine;
using GameStreamingHelper.Protocol;
using Button = System.Windows.Controls.Button;
using ListBox = System.Windows.Controls.ListBox;

namespace GameStreamingHelper.App;

/// <summary>The picture Moonlight shows for each application (E13h, docs/adr/0027, decision of E13g): in the card of Sunshine and in the
/// assistant. It only tells what was chosen; "Apply" does it.</summary>
internal sealed class CoverPicker : StackPanel
{
    private readonly FrameworkElement _owner;
    private readonly SunshineSetupService _sunshine;
    private readonly Action<Task> _fire;
    private readonly Action<SunshineParts, SunshineParts> _choose;
    private IReadOnlyList<SunshineCoveredApp> _drawn = [];
    private SunshineParts _parts;

    /// <summary>The picture the person chose here.</summary>
    private SunshineParts _taken;

    /// <param name="owner">The window.</param>
    /// <param name="sunshine">Keeps the picture of the person.</param>
    /// <param name="fire">Starts what does not end at once.</param>
    /// <param name="choose">Told the covers of an application and the chosen one, none when it is to stay as it is.</param>
    public CoverPicker(FrameworkElement owner, SunshineSetupService sunshine, Action<Task> fire, Action<SunshineParts, SunshineParts> choose)
    {
        (_owner, _sunshine, _fire, _choose) = (owner, sunshine, fire, choose);
        Visibility = Visibility.Collapsed;
    }

    /// <summary>Shows these applications, unless they are what it shows: the keyboard stays where it is.</summary>
    /// <param name="apps">All of them. A new one only shows while the part that makes it is chosen.</param>
    /// <param name="parts">What is chosen, with the covers.</param>
    public void Draw(IReadOnlyList<SunshineCoveredApp> apps, SunshineParts parts)
    {
        _parts = parts;
        IReadOnlyList<SunshineCoveredApp> shown = [.. apps.Where(app => !app.IsNew || parts.HasFlag(app.Part))];
        if (!shown.SequenceEqual(_drawn))
        {
            _drawn = shown;
            Redraw();
        }
    }

    /// <summary>Forgets what was chosen here.</summary>
    public void Reset()
    {
        _taken = SunshineParts.None;
        _parts &= ~SunshineCovers.All;
        Redraw();
    }

    /// <summary>Makes a cover of Playnite out of a picture, and chooses it.</summary>
    internal async Task TakeAsync(string path, TextBlock problem)
    {
        var cover = await Task.Run(() => _sunshine.TakePicture(path));
        problem.Visibility = cover == SunshineParts.None ? Visibility.Visible : Visibility.Collapsed;
        if (cover != SunshineParts.None)
        {
            _taken = cover;
            Choose(SunshineCovers.OfPlaynite, cover);
            Redraw();
        }
    }

    private void Redraw()
    {
        Children.Clear();
        Visibility = _drawn.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Children.Add(RowParts.Text("Text.CardTitle", "Cover.Title"));
        var hint = RowParts.Text("Text.Dim", "Cover.Hint");
        hint.Margin = _owner.Space("Space.Covers.Hint");
        Children.Add(hint);
        foreach (var app in _drawn)
        {
            var row = new Border { Child = RowOf(app) };
            row.SetResourceReference(StyleProperty, "Row");
            Children.Add(row);
        }
    }

    private StackPanel RowOf(SunshineCoveredApp app)
    {
        bool isPlaynite = app.Covers == SunshineCovers.OfPlaynite;
        var name = RowParts.Text("Text.Strong");
        name.Text = app.Name;
        var list = new ListBox();
        list.SetResourceReference(StyleProperty, "Covers");
        AutomationProperties.SetName(list, app.Name);
        foreach (var (cover, label, picture) in ChoicesOf(app))
        {
            var item = new ListBoxItem { Tag = cover, Content = picture };
            item.SetResourceReference(AutomationProperties.NameProperty, label);
            list.Items.Add(item);
        }

        list.SelectedItem = list.Items.Cast<ListBoxItem>().FirstOrDefault(item => (SunshineParts)item.Tag == SelectedOf(app) && !IsPlain(app));
        list.SelectionChanged += (_, _) => Choose(app.Covers, list.SelectedItem is ListBoxItem { Tag: SunshineParts cover } ? cover : SunshineParts.None);

        var choices = new WrapPanel { Margin = _owner.Space("Space.Covers"), Children = { list } };
        var row = new StackPanel { Children = { name, RowParts.Text("Text.Caption", "Cover." + (app.Picture is not null ? "Keep" : IsPlain(app) ? "Plain" : isPlaynite ? "Choose.Playnite" : "Choose")), choices } };
        if (isPlaynite)
        {
            var problem = RowParts.Text("Text.Body", "Cover.Failed");
            problem.Visibility = Visibility.Collapsed;
            AutomationProperties.SetLiveSetting(problem, AutomationLiveSetting.Polite);
            var browse = new Button { Margin = _owner.Space("Space.Left.2"), Padding = _owner.Space("Space.Button"), VerticalAlignment = VerticalAlignment.Center };
            browse.SetResourceReference(StyleProperty, "Button.Secondary");
            browse.SetResourceReference(ContentControl.ContentProperty, "Cover.Browse");
            browse.Click += (_, _) => Browse(problem);
            choices.Children.Add(browse);
            row.Children.Add(problem);
        }

        return row;
    }

    private void Browse(TextBlock problem)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "PNG, JPG, WebP|*.png;*.jpg;*.jpeg;*.webp" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            _fire(TakeAsync(dialog.FileName, problem));
        }
    }

    private void Choose(SunshineParts application, SunshineParts cover)
    {
        _parts = (_parts & ~application) | cover;
        _choose(application, cover);
    }

    /// <summary>The application is there with the picture of Sunshine, and nothing was chosen.</summary>
    private bool IsPlain(SunshineCoveredApp app) =>
        app is { IsNew: false, Current: SunshineParts.None, Picture: null } && SunshineCovers.ChosenIn(app.Covers, _parts) == SunshineParts.None;

    /// <summary>None is the picture the person has today.</summary>
    private SunshineParts SelectedOf(SunshineCoveredApp app) =>
        SunshineCovers.ChosenIn(app.Covers, _parts) is var chosen and not SunshineParts.None ? chosen
        : app.IsNew ? SunshineCovers.ChosenIn(app.Covers, app.Covers)
        : app.Current;

    private IEnumerable<(SunshineParts Cover, string Label, UIElement Picture)> ChoicesOf(SunshineCoveredApp app)
    {
        foreach (var cover in SunshineCovers.Each.Where(cover => app.Covers.HasFlag(cover) && !SunshineCovers.Own.HasFlag(cover)))
        {
            using var picture = SunshineCoverFiles.Open(cover);
            yield return (cover, "Cover." + cover.ToString()[(app.Covers == SunshineCovers.OfRescue ? "Rescue" : "Playnite").Length..], Shown(Read(picture)));
        }

        if (app.Picture is { } today)
        {
            yield return (SunshineParts.None, "Cover.Own", Shown(Read(today)));
        }

        var chosen = _parts & app.Covers & SunshineCovers.Own;
        var own = chosen != SunshineParts.None ? chosen : _taken != SunshineParts.None ? _taken : app.Picture is null ? app.Own : SunshineParts.None;
        if ((own & app.Covers) != SunshineParts.None)
        {
            yield return (own, app.Picture is null ? "Cover.Own" : "Cover.New", Shown(Read(_sunshine.PathOf(own))));
        }
    }

    /// <summary>A picture that cannot be shown here may still be right for Sunshine: an icon takes its place.</summary>
    private UIElement Shown(BitmapImage? picture) =>
        picture is null ? RowParts.Icon(_owner, "Icon.Library", "Brush.TextDim") : new System.Windows.Controls.Image { Source = picture, Stretch = Stretch.UniformToFill };

    private BitmapImage? Read(string path)
    {
        try
        {
            using var file = Path.IsPathFullyQualified(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete) : null;
            return file is null ? null : Read(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or ArgumentException)
        {
            return null;
        }
    }

    private BitmapImage Read(Stream stream)
    {
        var picture = new BitmapImage();
        picture.BeginInit();
        picture.CacheOption = BitmapCacheOption.OnLoad;

        // Twice what is shown, for a screen at 200%.
        picture.DecodePixelWidth = 2 * (int)(double)_owner.FindResource("Size.CoverChoiceWidth");
        picture.StreamSource = stream;
        picture.EndInit();
        picture.Freeze();
        return picture;
    }
}
