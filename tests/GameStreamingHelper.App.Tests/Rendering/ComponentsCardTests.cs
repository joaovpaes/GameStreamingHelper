using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Setup;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;
using Button = System.Windows.Controls.Button;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E21d (ADR 0027): the "Programs" card of the General screen, with four fake programs.</summary>
[Collection(Sta.Collection)]
public sealed class ComponentsCardTests : IDisposable
{
    private static readonly Size _tallWindow = new(1240, 2400);
    private static readonly bool[] _yesAndNo = [false, true];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "shtests", Guid.NewGuid().ToString("N"));
    private readonly FakeInstalled _installed = [];
    private readonly FakeDownloads _downloads = new();
    private readonly FakeInstaller _forThePerson;
    private readonly FakeInstaller _forThePc;
    private readonly FakeMainWindowEnvironment _environment = new();

    public ComponentsCardTests()
    {
        Directory.CreateDirectory(_folder);
        _forThePerson = new FakeInstaller(_installed);
        _forThePc = new FakeInstaller(_installed);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task With_the_switch_off_there_is_no_card_and_nobody_looks_at_the_PC()
    {
        await WithHostAsync(switchOn: false, host =>
        {
            Card(host).Shown.ShouldBeFalse();
            host.Components!.All.ShouldBeEmpty();
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task Everything_missing_is_installed_at_once()
    {
        await WithHostAsync(switchOn: true, async host =>
        {
            await LookAsync(host);
            var before = Card(host);
            before.InstallAll.ShouldBeTrue();
            before.Rows.ShouldBe(Enumerable.Repeat(new Row(null, Installed: false, "Install", Enabled: true), 4));

            Click(host, content => (Button)content.FindName("InstallAllButton"));
            await Eventually(() => host.Components!.All.All(state => state.Standing == ComponentStanding.Ready) && !host.Components.IsBusy);

            _forThePerson.Runs.ShouldHaveSingleItem().ShouldBe([ComponentId.Playnite]);
            _forThePc.Runs.ShouldHaveSingleItem().ShouldBe(
                [ComponentId.Sunshine, ComponentId.ViGEmBus, ComponentId.Rtss], "a single administrator prompt");
            var after = Card(host);
            after.InstallAll.ShouldBeFalse();
            after.Rows[0].ShouldBe(new Row(null, Installed: true, null, Enabled: false));
            after.Rows[1].Label.ShouldBe("Open its page");
            after.Rows[1].Sentence.ShouldNotBeNull().ShouldStartWith("Installed. What is left is to create the user and password");
        });
    }

    [Fact]
    public async Task The_page_of_a_new_Sunshine_opens_in_the_browser()
    {
        await WithHostAsync(switchOn: true, async host =>
        {
            await LookAsync(host);
            await host.Components!.InstallAsync([ComponentId.Sunshine], CancellationToken.None);

            Click(host, content => ButtonOf(content, ComponentId.Sunshine));

            _environment.Calls.ShouldBe(["OpenLink https://localhost:47990/"]);
            Card(host).Rows[1].ShouldBe(new Row(null, Installed: true, null, Enabled: false), "said once");
        });
    }

    [Fact]
    public async Task An_update_is_downloaded_by_one_click_and_installed_by_another()
    {
        _installed[ComponentId.Playnite] = new InstalledComponent("10.1");
        await WithHostAsync(switchOn: true, async host =>
        {
            await LookAsync(host);
            Card(host).Rows[0].ShouldBe(new Row($"You have 10.1. {ApprovedComponents.Playnite.Version} is available.", Installed: false, "Download", Enabled: true));

            Click(host, content => ButtonOf(content, ComponentId.Playnite));
            await Eventually(() => host.Components!.All[0].Step == ComponentStep.Downloaded && !host.Components.IsBusy);
            Card(host).Rows[0].ShouldBe(new Row($"{ApprovedComponents.Playnite.Version} is ready to install.", Installed: false, "Update now", Enabled: true));
            _forThePerson.Runs.ShouldBeEmpty();

            Click(host, content => ButtonOf(content, ComponentId.Playnite));
            await Eventually(() => host.Components!.All[0].Standing == ComponentStanding.Ready && !host.Components.IsBusy);
            Card(host).Rows[0].ShouldBe(new Row(null, Installed: true, null, Enabled: false));
        });
    }

    [Fact]
    public async Task While_one_is_downloaded_the_other_buttons_wait()
    {
        _downloads.Hold = new TaskCompletionSource();
        _downloads.OnDownload = progress => progress(40);
        await WithHostAsync(switchOn: true, async host =>
        {
            await LookAsync(host);
            Click(host, content => ButtonOf(content, ComponentId.Rtss));
            await Eventually(() => host.Components!.All[3].Percent == 40);

            var card = Card(host);
            card.Rows[3].Sentence.ShouldBe($"Downloading {ApprovedComponents.Rtss.Version}: 40%");
            card.Rows.ShouldAllBe(row => !row.Enabled);

            _downloads.Hold.SetResult();
            await Eventually(() => !host.Components!.IsBusy);
        });
    }

    [Fact]
    public async Task Each_button_says_which_program_it_is_about()
    {
        await WithHostAsync(switchOn: true, async host =>
        {
            await LookAsync(host);

            Sta.Run(() => AutomationProperties.GetName(ButtonOf(Open(host), ComponentId.ViGEmBus))).ShouldBe("Install Virtual controller (ViGEmBus)");
        });
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void Every_program_sentence_and_button_has_its_text(string language)
    {
        var missing = Sta.Run(() =>
        {
            Sta.UseTexts(longer: false, language);
            try
            {
                string[] keys =
                [
                    .. Enum.GetNames<ComponentId>().SelectMany(id => new[] { "Name." + id, "Use." + id, "License." + id }),
                    .. Enum.GetValues<ComponentAction>().Where(action => action != ComponentAction.None).Select(action => "Do." + action),
                    .. EveryRow().Select(row => row.Sentence).OfType<string>().Distinct().Select(sentence => "Row." + sentence),
                    "Notice.Title",
                    "Notice.Text",
                ];
                return keys.Where(key => System.Windows.Application.Current.TryFindResource("Component." + key) is not string).ToArray();
            }
            finally
            {
                Sta.UseTexts(longer: false);
            }
        });

        missing.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("missing", "Dark")]
    [InlineData("missing", "Light")]
    [InlineData("mixed", "Dark")]
    [InlineData("mixed", "Light")]
    public async Task The_programs_card_matches_its_reference_picture(string state, string theme)
    {
        await WithHostAsync(switchOn: true, async host =>
        {
            await PrepareAsync(host, state);

            string? problem = Sta.Run(() => ReferencePictures.Compare($"general-components-{state}-{theme.ToLowerInvariant()}-100", Draw(host, theme)));

            (problem ?? string.Empty).ShouldBeEmpty();
        });
    }

    private async Task PrepareAsync(AppHost host, string state)
    {
        if (state == "mixed")
        {
            // One of each: ready, an update, just installed and waiting for a restart, and a problem.
            _installed[ComponentId.Playnite] = new InstalledComponent(ApprovedComponents.Playnite.Version);
            _installed[ComponentId.Sunshine] = new InstalledComponent("2026.906.222525");
            _forThePc.Results[ComponentId.ViGEmBus] = new ComponentInstallResult(ComponentInstallOutcome.RestartNeeded, 3010);
            _forThePc.Open.Add(ComponentId.Rtss);
        }

        await LookAsync(host);
        if (state == "mixed")
        {
            await host.Components!.InstallAsync([ComponentId.ViGEmBus, ComponentId.Rtss], CancellationToken.None);
        }
    }

    private static IEnumerable<ComponentRow> EveryRow() =>
        from id in Enum.GetValues<ComponentId>()
        from standing in Enum.GetValues<ComponentStanding>()
        from step in Enum.GetValues<ComponentStep>()
        from problem in Enum.GetValues<ComponentProblem>()
        from after in _yesAndNo
        select ComponentRow.For(new ComponentState(id, standing, null, step, 0, problem, RestartNeeded: after, JustArrived: !after), busy: false);

    private CroppedBitmap Draw(AppHost host, string theme)
    {
        var content = Open(host, theme);
        content.Measure(_tallWindow);
        content.Arrange(new Rect(_tallWindow));
        content.UpdateLayout();
        var page = new RenderTargetBitmap((int)_tallWindow.Width, (int)_tallWindow.Height, 96, 96, PixelFormats.Pbgra32);
        page.Render(content);
        var card = (FrameworkElement)content.FindName("ComponentsPanel");
        Point corner = card.TranslatePoint(default, content);
        var picture = new CroppedBitmap(page, new Int32Rect((int)corner.X, (int)corner.Y, (int)Math.Ceiling(card.ActualWidth), (int)Math.Ceiling(card.ActualHeight)));
        picture.Freeze();
        return picture;
    }

    private FrameworkElement Open(AppHost host, string theme = "Dark") => PageLayout.Open(host, _environment, "General", theme);

    /// <summary>The look of the page itself runs in the background; this one is waited for.</summary>
    private static async Task LookAsync(AppHost host)
    {
        await Eventually(() => !host.Components!.IsBusy);
        host.Components!.Look();
    }

    private void Click(AppHost host, Func<FrameworkElement, Button> find) => Sta.Run(() =>
    {
        find(Open(host)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        return true;
    });

    private static Button ButtonOf(FrameworkElement content, ComponentId id) => (Button)RowPanel(content, (int)PositionOf(id)).Children[2];

    private static int PositionOf(ComponentId id) => ApprovedComponents.All.ToList().FindIndex(component => component.Id == id);

    private static StackPanel RowPanel(FrameworkElement content, int position) =>
        (StackPanel)Line(content, position).Children[1];

    private static DockPanel Line(FrameworkElement content, int position) =>
        (DockPanel)((Border)((StackPanel)content.FindName("ComponentsList")).Children[position]).Child;

    private Seen Card(AppHost host) => Sta.Run(() =>
    {
        var content = Open(host);
        int rows = ((StackPanel)content.FindName("ComponentsList")).Children.Count;
        return new Seen(
            ((UIElement)content.FindName("ComponentsPanel")).Visibility == Visibility.Visible,
            ((UIElement)content.FindName("InstallAllButton")).Visibility == Visibility.Visible,
            [.. Enumerable.Range(0, rows).Select(position => Read(content, position))]);
    });

    private static Row Read(FrameworkElement content, int position)
    {
        var right = RowPanel(content, position);
        var button = (Button)right.Children[2];
        var sentence = (TextBlock)((StackPanel)Line(content, position).Children[2]).Children[2];
        return new Row(
            sentence.Visibility == Visibility.Visible ? sentence.Text : null,
            right.Children[1].Visibility == Visibility.Visible,
            button.Visibility == Visibility.Visible ? button.Content as string : null,
            button.IsEnabled);
    }

    private async Task WithHostAsync(bool switchOn, Func<AppHost, Task> check)
    {
        var settings = AppSettings.CreateDefault();
        var host = await AppHost.StartOfflineAsync(settings with { Features = settings.Features.With(FeatureCatalog.SetupAssistantKey, false).With(FeatureCatalog.ComponentsKey, switchOn) }, _folder);
        try
        {
            host.UseComponents(_installed, _downloads, _forThePerson, _forThePc, new FakePcSetup(_forThePc, new FakeSunshine(string.Empty)), () => false);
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

    private sealed record Row(string? Sentence, bool Installed, string? Label, bool Enabled);

    private sealed record Seen(bool Shown, bool InstallAll, IReadOnlyList<Row> Rows);
}
