using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E40, ADR 0052: once a device has its profile, the app says that trying a game on it and tuning that game is up to
/// the person. On the PC and in the overlay, where the profile is made.</summary>
[Collection(Sta.Collection)]
public sealed class NewDeviceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sh-new-device-" + Guid.NewGuid().ToString("N"));

    public NewDeviceTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Saving_the_profile_of_a_device_says_to_try_it_and_only_the_first_time()
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            await host.Devices.RecordConnectionAsync("Steam Deck", profileName: null, default, CancellationToken.None);

            var (first, again, expected, saved, end) = Sta.Run(() =>
            {
                var content = PageLayout.Open(host, new FakeMainWindowEnvironment(), "Devices");
                var line = (Border)((Panel)content.FindName("DevicesList")).Children[0];
                Click(((DockPanel)line.Child).Children.OfType<Button>().Last());
                string once = Save(content);
                content.UpdateLayout();
                var message = (TextBlock)content.FindName("ProfilesMessage");
                double bottom = message.TranslatePoint(new Point(0, message.ActualHeight), content).Y;
                string twice = Save(content);
                return (once, twice, (string)content.FindResource("Devices.ProfileSaved"), (string)content.FindResource("Profiles.Saved"), bottom);
            });

            first.ShouldBe(expected);
            first.ShouldContain("10 minutes");
            end.ShouldBeInRange(1, PageLayout.WindowSize.Height, "the answer is seen without scrolling (D-PERFIL-AVISO-LONGE)");
            again.ShouldBe(saved, "the device is not new any more");
            host.Settings.Current.Profiles.ShouldContain(profile => profile.Match.ClientNames.Contains("Steam Deck"));
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    // The window at its smallest, with every text 40% longer: the answer wraps, it is never cut.
    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public async Task The_answer_fits_the_smallest_window(string language)
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            bool isCut = Sta.Run(() =>
            {
                Sta.UseTexts(longer: true, language);
                var content = PageLayout.Open(host, new FakeMainWindowEnvironment(), "Profiles");
                Click((Button)content.FindName("NewProfileButton"));
                var message = (TextBlock)content.FindName("ProfilesMessage");
                message.Text = (string)content.FindResource("Devices.ProfileSaved");
                var smallest = new Size((double)content.FindResource("Size.WindowMinWidth"), (double)content.FindResource("Size.WindowMinHeight"));
                content.Measure(smallest);
                content.Arrange(new Rect(smallest));
                content.UpdateLayout();
                message.ActualHeight.ShouldBeGreaterThan(0);
                return LayoutInformation.GetLayoutClip(message) is not null;
            });

            isCut.ShouldBeFalse();
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    [Fact]
    public async Task The_answer_goes_away_with_the_next_edit_but_the_draft_stays()
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            await host.Devices.RecordConnectionAsync("Steam Deck", profileName: null, default, CancellationToken.None);

            var (draft, edited) = Sta.Run(() =>
            {
                var content = PageLayout.Open(host, new FakeMainWindowEnvironment(), "Devices");
                var line = (Border)((Panel)content.FindName("DevicesList")).Children[0];
                Click(((DockPanel)line.Child).Children.OfType<Button>().Last());
                var message = (TextBlock)content.FindName("ProfilesMessage");
                var name = (TextBox)content.FindName("ProfileNameBox");
                name.Text = "Deck";
                string before = message.Text;
                Save(content).ShouldNotBeEmpty();
                name.Text = "Deck 2";
                return (before, message.Text);
            });

            draft.ShouldContain("Steam Deck");
            edited.ShouldBeEmpty("it is not saved any more");
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    [Fact]
    public async Task A_profile_of_no_device_is_only_saved()
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            var (said, saved) = Sta.Run(() =>
            {
                var content = PageLayout.Open(host, new FakeMainWindowEnvironment(), "Profiles");
                Click((Button)content.FindName("NewProfileButton"));
                ((TextBox)content.FindName("ProfileNameBox")).Text = "Spare";
                return (Save(content), (string)content.FindResource("Profiles.Saved"));
            });

            said.ShouldBe(saved);
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    // The note is the longest the Profiles tab has: it has to fit, also in the narrowest panel.
    [Theory]
    [InlineData("en", "Overlay.NewProfile.Created", "10 minutes")]
    [InlineData("en", "Overlay.NewProfile.CreatedForNext", "10 minutes")]
    [InlineData("pt-BR", "Overlay.NewProfile.Created", "10 minutos")]
    [InlineData("pt-BR", "Overlay.NewProfile.CreatedForNext", "10 minutos")]
    public void The_overlay_says_it_too_and_the_note_fits(string language, string key, string howLong)
    {
        var (note, clipped) = Sta.Run(() =>
        {
            Sta.UseTexts(longer: false, language);
            string text = ((string)System.Windows.Application.Current.FindResource(key)).Replace("{0}", "Notebook do escritório", StringComparison.Ordinal);
            var window = OverlayLayout.Open("Profiles", note: text, width: 512);
            return (text, VisualRules.ClippedTexts(window.PanelBorder));
        });

        note.ShouldContain(howLong);
        clipped.ShouldBeEmpty();
    }

    /// <summary>Saves the profile on the screen and lets the window's thread work until it says how it went (30 s at most).</summary>
    private static string Save(FrameworkElement content)
    {
        var message = (TextBlock)content.FindName("ProfilesMessage");
        var dispatcher = Dispatcher.CurrentDispatcher;
        message.Text = string.Empty;
        dispatcher.Invoke(() => Click((Button)content.FindName("SaveProfileButton")));
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (message.Text.Length == 0 && clock.Elapsed < TimeSpan.FromSeconds(30))
        {
            dispatcher.Invoke(() => { }, DispatcherPriority.Background);
            Thread.Sleep(10);
        }

        return message.Text;
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
}
