using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;
using Button = System.Windows.Controls.Button;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E4c (ADR 0028, section 3): the "Updates" row of the General screen, from "Check now" to "Update now".</summary>
[Collection(Sta.Collection)]
public sealed class UpdateRowTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "shtests", Guid.NewGuid().ToString("N"));
    private readonly FakeUpdater _updater = new();
    private readonly FakeMainWindowEnvironment _environment = new();
    private bool _streamOn;

    public UpdateRowTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Without_the_switch_or_the_installer_the_row_only_says_the_version(bool switchOn, bool installed)
    {
        await WithHostAsync(switchOn, installed, host =>
        {
            var row = Row(host);

            row.Button.Visibility.ShouldBe(Visibility.Collapsed);
            row.Text.ShouldBe("Version 0.0.0");
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task The_same_button_checks_downloads_and_updates()
    {
        await WithHostAsync(switchOn: true, installed: true, async host =>
        {
            Row(host).ShouldBe("Version 0.0.0 · check automatically", "Check now");

            await ClickAsync(host, AppUpdateStep.Available);
            Row(host).ShouldBe("Version 0.0.0 · 0.3.1 is available (72 MB)", "Download");

            await ClickAsync(host, AppUpdateStep.Downloaded);
            Row(host).ShouldBe("Version 0.0.0 · 0.3.1 is ready. The app closes and opens again by itself in a few seconds.", "Update now");
            _environment.Calls.ShouldBeEmpty("nothing closes before the last click");

            await ClickAsync(host, AppUpdateStep.Installing);
            await Eventually(() => _environment.Calls.Contains("ExitApp"));
            _updater.Installs.ShouldBe(1);
            Row(host).ShouldBe("Version 0.0.0 · closing to update…", "Update now", enabled: false);
        });
    }

    [Fact]
    public async Task With_a_stream_on_the_click_says_why_it_waits()
    {
        await WithHostAsync(switchOn: true, installed: true, async host =>
        {
            _streamOn = true;

            Click(host);
            await Eventually(() => host.Updates!.State.Problem == AppUpdateProblem.StreamOn);

            Row(host).ShouldBe("Version 0.0.0 · there is a stream now, and the app never updates during one. Go on when it ends.", "Check now");
            _updater.Looks.ShouldBe(0);
        });
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void Every_sentence_and_button_has_its_text(string language)
    {
        var missing = Sta.Run(() =>
        {
            Sta.UseTexts(longer: false, language);
            try
            {
                string[] keys =
                [
                    .. Enum.GetNames<AppUpdateStep>().Select(name => "Update.Row." + name),
                    .. Enum.GetNames<AppUpdateProblem>().Select(name => "Update.Row." + name),
                    .. Enum.GetNames<AppUpdateAction>().Select(name => "Update.Do." + name),
                ];
                return keys.Where(key => System.Windows.Application.Current.TryFindResource(key) is not string).ToArray();
            }
            finally
            {
                Sta.UseTexts(longer: false);
            }
        });

        missing.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("idle", "Dark")]
    [InlineData("idle", "Light")]
    [InlineData("ready", "Dark")]
    [InlineData("ready", "Light")]
    [InlineData("not-installed", "Dark")]
    [InlineData("not-installed", "Light")]
    public async Task The_updates_row_matches_its_reference_picture(string state, string theme)
    {
        await WithHostAsync(switchOn: true, installed: true, async host =>
        {
            if (state != "idle")
            {
                await host.Updates!.LookAsync(CancellationToken.None);
                await host.Updates.DownloadAsync(CancellationToken.None);
            }

            if (state == "not-installed")
            {
                host.Updates!.ReopenedFrom(_updater.CurrentVersion);
            }

            string? problem = Sta.Run(() => ReferencePictures.Compare($"general-updates-{state}-{theme.ToLowerInvariant()}-100", Draw(host, theme)));

            (problem ?? string.Empty).ShouldBeEmpty();
        });
    }

    private CroppedBitmap Draw(AppHost host, string theme)
    {
        var content = PageLayout.Open(host, _environment, "General", theme);
        var page = new RenderTargetBitmap((int)PageLayout.WindowSize.Width, (int)PageLayout.WindowSize.Height, 96, 96, PixelFormats.Pbgra32);
        page.Render(content);
        var card = (FrameworkElement)content.FindName("GeneralList");
        Point corner = card.TranslatePoint(default, content);
        var picture = new CroppedBitmap(page, new Int32Rect((int)corner.X, (int)corner.Y, (int)Math.Ceiling(card.ActualWidth), (int)Math.Ceiling(card.ActualHeight)));
        picture.Freeze();
        return picture;
    }

    private async Task ClickAsync(AppHost host, AppUpdateStep until)
    {
        Click(host);
        await Eventually(() => host.Updates!.State.Step == until);
    }

    private void Click(AppHost host) => Sta.Run(() =>
    {
        ((Button)PageLayout.Open(host, _environment, "General").FindName("UpdateButton")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        return true;
    });

    private Seen Row(AppHost host) => Sta.Run(() =>
    {
        var content = PageLayout.Open(host, _environment, "General");
        var button = (Button)content.FindName("UpdateButton");
        return new Seen(((TextBlock)content.FindName("AppVersionText")).Text, button.Content as string, button.IsEnabled, button);
    });

    private async Task WithHostAsync(bool switchOn, bool installed, Func<AppHost, Task> check)
    {
        var settings = AppSettings.CreateDefault();
        var host = await AppHost.StartOfflineAsync(settings with { Features = settings.Features.With(FeatureCatalog.AppUpdatesKey, switchOn) }, _folder);
        try
        {
            if (installed)
            {
                host.UseUpdater(_updater, () => _streamOn);
            }

            await check(host);
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    private static async Task Eventually(Func<bool> condition)
    {
        var limit = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            (DateTime.UtcNow < limit).ShouldBeTrue("waited 30 s");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    private sealed record Seen(string Text, string? Label, bool Enabled, Button Button)
    {
        public void ShouldBe(string text, string label, bool enabled = true) => (Text, Label, Enabled).ShouldBe((text, label, enabled));
    }

    private sealed class FakeUpdater : IAppUpdater
    {
        public string CurrentVersion => "0.0.0";

        public int Looks { get; private set; }

        public int Installs { get; private set; }

        public Task<AppUpdate?> LookAsync(CancellationToken cancellationToken)
        {
            Looks++;
            return Task.FromResult<AppUpdate?>(new AppUpdate("0.3.1", 75_300_000, Downloaded: false));
        }

        public Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken) => Task.CompletedTask;

        public void InstallOnceClosed(IReadOnlyList<string> restartArguments) => Installs++;
    }
}
