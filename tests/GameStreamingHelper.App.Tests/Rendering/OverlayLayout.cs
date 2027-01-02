using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.DesktopWindows;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using Shouldly;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>Opens a screen of the real overlay window with fixed data, laid out at the design size
/// (a panel 768 wide on a 1080 high screen, scale 1 whatever the screen of the machine), never shown.</summary>
internal static class OverlayLayout
{
    public static readonly string[] ScreenNames = ["Home", "Profiles", "ProfilesCreate", "Adjust", "Windows", "Shortcuts", "Problem", "Control", "ControlCloseGame", "ControlScope"];

    private static readonly Size _screen = new(1920, 1080);

    private static readonly DateTimeOffset _streamStart = new(2026, 1, 1, 20, 0, 0, TimeSpan.Zero);

    /// <summary>The game the fixed data has frozen.</summary>
    private static ProcessIdentity Game => new(10, "ashen_keep", _streamStart.AddMinutes(1));

    /// <summary>The overlay window on <paramref name="screenName"/>; its <c>PanelBorder</c> is the panel. The start note
    /// is what did not work when the stream began (PV10); null in the reference pictures. <paramref name="rows"/> fills the lists
    /// with that many items, and <paramref name="down"/> is how many times Down is pressed.</summary>
    public static OverlayWindow Open(string screenName, OverlayNowPlaying? nowPlaying = null, string? startNote = null, string note = "Profile applied", double width = 768,
        int rows = 0, int down = 0, string language = "en", bool longer = false)
    {
        // The overlay is always dark and always asks the app for its texts: put both in place, whatever ran before.
        Sta.UseTheme("Dark");
        Sta.UseTexts(longer, language);
        var window = new OverlayWindow();
        window.PanelHost.LayoutTransform = Transform.Identity;
        window.FooterHost.LayoutTransform = Transform.Identity;
        window.ConfirmLayer.LayoutTransform = Transform.Identity;
        window.PanelBorder.Width = width;

        var view = new OverlayView("Streaming to Tablet", false, note, OverlayNoteKind.Ok, false, true, true, nowPlaying, Game, startNote);
        window.Render(Model(screenName, rows, down), view);

        var content = (FrameworkElement)window.Content;
        content.Measure(_screen);
        content.Arrange(new Rect(_screen));
        content.UpdateLayout();
        return window;
    }

    public static BitmapSource Draw(OverlayWindow window, int dpi) => Draw(window.PanelBorder, dpi);

    public static BitmapSource Draw(FrameworkElement panel, int dpi)
    {
        double scale = dpi / 96.0;
        var bitmap = new RenderTargetBitmap((int)(panel.ActualWidth * scale), (int)(panel.ActualHeight * scale), dpi, dpi, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new VisualBrush(panel), null, new Rect(0, 0, panel.ActualWidth, panel.ActualHeight));
        }

        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>The rows the controller moves over: the cards marked as rows.</summary>
    public static IReadOnlyList<Border> Rows(OverlayWindow window) =>
        [.. window.PanelHost.Children.OfType<Border>().Where(b => b.Tag as string == OverlayWindow.RowTag)];

    private static OverlayModel Model(string screenName, int rows, int down)
    {
        ClientProfile[] profiles = [Profile("tv-4k", "TV 4K", ProfileValueMode.Fixed), Profile("tablet", "Tablet", ProfileValueMode.FollowClient)];
        if (rows > 0)
        {
            profiles = [.. Enumerable.Range(1, rows).Select(i => Profile(i == 1 ? "tv-4k" : "p" + i, "Row " + i, ProfileValueMode.Fixed))];
        }

        var model = new OverlayModel();
        model.Configure(
            new ProfilesModel(profiles, null, "tv-4k", "tv-4k"),
            new AdjustModel(ActiveEnvironment.FromProfile(profiles[0], null), profiles, null, [new Resolution(1920, 1080), new Resolution(3840, 2160)], screenRate: 180));
        if (screenName == "ProfilesCreate")
        {
            model.Configure(
                new ProfilesModel(profiles, new ClientRequest { Name = "Fire TV" }, "tv-4k", "tv-4k"),
                new AdjustModel(ActiveEnvironment.FromProfile(profiles[0], null), profiles, new ClientRequest { Name = "Fire TV" }, [new Resolution(3840, 2160)]));
            model.ConfigureNewProfile("tv-4k");
        }

        model.ConfigureShortcuts(new ShortcutsModel(rows == 0
            ? ShortcutsSettings.FactoryDefaults
            : [.. Enumerable.Range(1, rows).Select(i => ShortcutsSettings.FactoryDefaults[0] with { Name = "Row " + i })]));
        model.ConfigurePackage();
        model.ConfigureMarkProblem();
        model.ConfigureBackToPlaynite();
        model.ConfigureCloseGame();
        model.ConfigureEndSession();
        model.ConfigureDesktopMode();
        model.ShowEndSession(true);
        model.ConfigureRtssOsd();
        model.ShowRtssOsd(true);
        model.ConfigureMouse();
        model.ShowCursor(true);
        model.ConfigureWindows(Windows(rows));

        // The Controle tab only where it is drawn: configured, it also lights up its icon in the row.
        if (screenName.StartsWith("Control", StringComparison.Ordinal))
        {
            var settings = AppSettings.CreateDefault() with
            {
                Controller = new ControllerSettings { CloseGame = new CloseGameSettings { Enabled = true } },
                Profiles = profiles,
            };
            model.ConfigureControl(new ControlModel(settings, "tablet"));
        }

        NavInput[] toControl = [NavInput.NextTab, NavInput.NextTab, NavInput.NextTab, NavInput.NextTab, NavInput.NextTab];
        (NavInput[] Presses, OverlayScreen Screen) path = screenName switch
        {
            "Home" => ([], OverlayScreen.Home),
            "Profiles" => ([NavInput.NextTab], OverlayScreen.Profiles),
            "ProfilesCreate" => ([NavInput.NextTab, NavInput.Down, NavInput.Down], OverlayScreen.Profiles),
            "Adjust" => ([NavInput.NextTab, NavInput.NextTab], OverlayScreen.Adjust),
            "Windows" => ([NavInput.NextTab, NavInput.NextTab, NavInput.NextTab], OverlayScreen.Windows),
            "Shortcuts" => ([NavInput.NextTab, NavInput.NextTab, NavInput.NextTab, NavInput.NextTab], OverlayScreen.Shortcuts),
            "Problem" => ([NavInput.NextTab, NavInput.NextTab, NavInput.NextTab, NavInput.NextTab, NavInput.NextTab], OverlayScreen.Problem),
            "Control" => (toControl, OverlayScreen.Control),
            "ControlCloseGame" => ([.. toControl, NavInput.Down, NavInput.Confirm], OverlayScreen.Control),
            "ControlScope" => ([.. toControl, NavInput.Confirm, NavInput.Down, NavInput.Confirm], OverlayScreen.Control),
            _ => throw new ArgumentOutOfRangeException(nameof(screenName), screenName, null),
        };
        foreach (var press in path.Presses)
        {
            model.Handle(press);
        }

        for (int i = 0; i < down; i++)
        {
            model.Handle(NavInput.Down);
        }

        model.Screen.ShouldBe(path.Screen);
        return model;
    }

    /// <summary>The four windows of screen 30 of the prototype.</summary>
    private static WindowsModel Windows(int rows)
    {
        DesktopWindow[] windows =
        [
            new(1, "Ashen Keep", Game, false, false),
            new(2, "Playnite", new(11, "Playnite.FullscreenApp", _streamStart.AddMinutes(1)), false, false),
            new(3, "Neon Coast GT", new(12, "neon_coast", _streamStart.AddMinutes(1)), true, false),
            new(4, "Discord", new(13, "Discord", _streamStart.AddHours(-1)), false, false),
        ];
        if (rows > 0)
        {
            windows = [.. Enumerable.Range(1, rows).Select(i => new DesktopWindow(i, "Row " + i, new(20 + i, "program", _streamStart.AddMinutes(1)), true, true))];
        }

        var settings = AppSettings.CreateDefault() with { Launcher = new LauncherSettings { ProcessNames = ["Playnite.FullscreenApp"] } };
        return new WindowsModel(windows, new WindowRules(settings, _streamStart));
    }

    private static ClientProfile Profile(string id, string name, ProfileValueMode mode) => new()
    {
        Id = id,
        Name = name,
        Display = new DisplayProfileSettings
        {
            Resolution = new ProfileValue<Resolution> { Mode = mode, FixedValue = new Resolution(3840, 2160) },
            Hdr = new ProfileValue<bool> { Mode = mode, FixedValue = true },
            FpsLimit = new ProfileValue<int> { Mode = mode, FixedValue = 60 },
        },
    };
}
