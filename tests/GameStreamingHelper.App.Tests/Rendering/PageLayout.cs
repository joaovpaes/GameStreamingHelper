using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Monitoring;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>Opens a page of the real main window, laid out at the fixed test size (nothing is shown on screen).</summary>
internal static class PageLayout
{
    public static readonly string[] PageNames = ["Panel", "Profiles", "Devices", "Controller", "Shortcuts", "Log", "General"];

    public static readonly Size WindowSize = new(1240, 800);

    public static FrameworkElement Open(
        AppHost host, IMainWindowEnvironment environment, string page, string theme = "Dark", SessionStatus? status = null,
        IReadOnlyList<SunshineCommand>? oldCommands = null)
    {
        Sta.UseTheme(theme);
        var window = new MainWindow(host, environment);
        var content = (FrameworkElement)window.Content;
        var nav = (ListBox)content.FindName("NavList");
        nav.SelectedItem = nav.Items.Cast<ListBoxItem>().Single(i => (string)i.Tag == page);

        // The window is never shown, so its own refresh does not run: the state is given here.
        window.ShowPanel(status ?? new SessionStatus(SessionStatusKind.Idle));
        if (oldCommands is not null)
        {
            window.ShowOldCommands(oldCommands);
        }


        content.Measure(WindowSize);
        content.Arrange(new Rect(WindowSize));
        content.UpdateLayout();
        return content;
    }

    /// <summary>What was laid out, as it is drawn on a screen of this scale (96 is 100%).</summary>
    /// <param name="content">What was laid out.</param>
    /// <param name="dpi">The scale of the screen.</param>
    /// <param name="screen">The size of the screen, for a window that fits itself to it; null is the size of the content.</param>
    public static RenderTargetBitmap Picture(FrameworkElement content, int dpi = 96, Size? screen = null)
    {
        double scale = dpi / 96.0;
        var size = screen ?? new Size(content.ActualWidth, content.ActualHeight);
        var picture = new RenderTargetBitmap((int)(size.Width * scale), (int)(size.Height * scale), dpi, dpi, PixelFormats.Pbgra32);
        picture.Render(content);
        picture.Freeze();
        return picture;
    }
}
