using System.Windows;
using System.Windows.Controls;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Monitoring;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E18m: the Dashboard as in the prototype: the band of the stream and four blocks.</summary>
[Collection(Sta.Collection)]
public sealed class PanelPageTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sh-panel-" + Guid.NewGuid().ToString("N"));

    public PanelPageTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static readonly string[] _blockNames = ["ResolutionValue", "HdrValue", "FpsValue", "PlayniteValue"];

    private static readonly SunshineCommand[] _oldCommands =
    [
        new(SunshineCommandPlace.Do, null, "\"C:\\Apps\\GameStreamingHelper.Trigger.exe\" start"),
        new(SunshineCommandPlace.Undo, "Playnite", "\"C:\\Apps\\GameStreamingHelper.Trigger.exe\" end"),
        new(SunshineCommandPlace.Command, "Playnite", "\"C:\\Apps\\GameStreamingHelper.LaunchWait.exe\" \"C:\\Playnite\\Playnite.FullscreenApp.exe\""),
    ];

    private static string TextOf(FrameworkElement content, string name) => ((TextBlock)content.FindName(name)).Text;

    [Fact]
    public async Task Without_a_stream_the_blocks_show_a_dash_and_there_are_no_buttons()
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            var seen = Sta.Run(() =>
            {
                var content = PageLayout.Open(host, new FakeMainWindowEnvironment(), "Panel");
                return (
                    Title: TextOf(content, "StatusText"),
                    Values: _blockNames.Select(n => TextOf(content, n)).ToList(),
                    Actions: ((UIElement)content.FindName("HeroActions")).Visibility);
            });

            seen.Values.ShouldAllBe(v => v == "—");
            seen.Actions.ShouldBe(Visibility.Collapsed);
            seen.Title.ShouldNotBeNullOrWhiteSpace();
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    // ADR 0071, item 8: Sunshine still calls the app by its old name.
    [Fact]
    public async Task Old_commands_of_Sunshine_are_listed_with_where_each_goes_and_the_text_to_paste()
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            var seen = Sta.Run(() =>
            {
                var content = PageLayout.Open(host, new FakeMainWindowEnvironment(), "Panel", oldCommands: _oldCommands);
                return (
                    Place: ((UIElement)content.FindName("OldCommandsCallout")).Visibility,
                    Rows: ((ItemsControl)content.FindName("OldCommandsList")).Items.Cast<OldCommandRow>().ToList());
            });

            seen.Place.ShouldBe(Visibility.Visible);
            seen.Rows.Select(row => row.Text).ShouldBe(_oldCommands.Select(command => command.Text));
            seen.Rows[0].Where.ShouldContain("Do");
            seen.Rows[1].Where.ShouldContain("Undo");
            seen.Rows[1].Where.ShouldContain("Playnite");
            seen.Rows.Select(row => row.Where).ShouldBeUnique();
            seen.Rows.ShouldAllBe(row => row.CopyName.Contains(row.Where));
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    // From Sunshine's file to the screen, with nothing in between made up.
    [Fact]
    public async Task What_the_check_finds_in_Sunshine_reaches_the_Panel()
    {
        string sunshine = Directory.CreateDirectory(Path.Combine(_folder, "sunshine")).FullName;
        await File.WriteAllTextAsync(
            Path.Combine(sunshine, "apps.json"),
            """{"apps":[{"name":"Playnite","prep-cmd":[{"do":"C:/Old/SunshineHelper.Trigger.exe start"}]}]}""",
            TestContext.Current.CancellationToken);
        var host = await AppHost.StartOfflineAsync(
            AppSettings.CreateDefault() with { SunshineLogPath = Path.Combine(sunshine, "sunshine.log") }, _folder);
        try
        {
            host.MissingTrigger.Check();

            var rows = Sta.Run(() =>
            {
                var window = new MainWindow(host, new FakeMainWindowEnvironment());
                window.ShowPanel(new SessionStatus(SessionStatusKind.Idle));
                return ((ItemsControl)window.FindName("OldCommandsList")).Items.Cast<OldCommandRow>().Select(row => row.Text).ToList();
            });

            rows.ShouldBe([$"\"{Path.Combine(AppContext.BaseDirectory, "GameStreamingHelper.Trigger.exe")}\" start"]);
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    [Fact]
    public async Task Without_old_commands_nothing_is_said()
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            Sta.Run(() => ((UIElement)PageLayout.Open(host, new FakeMainWindowEnvironment(), "Panel").FindName("OldCommandsCallout")).Visibility)
                .ShouldBe(Visibility.Collapsed);
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    // The Panel reads everything again every 2 s: rebuilding the list would take the focus off the button.
    [Fact]
    public async Task The_same_commands_again_keep_the_list_as_it_is()
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            Sta.Run(() =>
            {
                var window = new MainWindow(host, new FakeMainWindowEnvironment());
                var list = (ItemsControl)window.FindName("OldCommandsList");
                window.ShowOldCommands(_oldCommands);
                object before = list.ItemsSource;
                window.ShowOldCommands([.. _oldCommands]);
                bool same = ReferenceEquals(before, list.ItemsSource);
                window.ShowOldCommands([]);
                return (same, list.Items.Count);
            }).ShouldBe((true, 0));
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    [Fact]
    public async Task During_a_stream_the_band_names_the_device_and_the_blocks_show_what_is_in_effect()
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            var status = new SessionStatus(SessionStatusKind.Active, "XBOX · Sala", "sala-4k", new DateTimeOffset(2026, 12, 11, 21, 14, 0, TimeSpan.Zero))
            {
                Active = new ActiveEnvironment
                {
                    ProfileId = "sala-4k",
                    Environment = new DesiredEnvironment { Resolution = new Resolution(3840, 2160), Hdr = true, FpsLimit = 60 },
                },
            };
            var seen = Sta.Run(() =>
            {
                var content = PageLayout.Open(host, new FakeMainWindowEnvironment(), "Panel", status: status);
                return (
                    Title: TextOf(content, "StatusText"),
                    Resolution: TextOf(content, "ResolutionValue"),
                    Hdr: TextOf(content, "HdrValue"),
                    Fps: TextOf(content, "FpsValue"),
                    Actions: ((UIElement)content.FindName("HeroActions")).Visibility);
            });

            seen.Title.ShouldBe("XBOX · Sala");
            seen.Resolution.ShouldBe("3840 × 2160");
            seen.Hdr.ShouldNotBe("—");
            seen.Fps.ShouldContain("60");
            seen.Actions.ShouldBe(Visibility.Visible);
        }
        finally
        {
            await host.DisposeAsync();
        }
    }
}
