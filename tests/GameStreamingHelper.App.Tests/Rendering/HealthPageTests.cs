using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Setup;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Startup;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;
using Button = System.Windows.Controls.Button;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E5c (ADR 0027): the Health screen and its number on the menu, over made-up findings.</summary>
[Collection(Sta.Collection)]
public sealed class HealthPageTests : IDisposable
{
    private static readonly HealthItem[] _ready =
    [
        new(HealthSubject.Sunshine, HealthLevel.Ok, HealthFinding.SunshineReady, Detail: "2026.914.233613"),
        new(HealthSubject.SunshineLog, HealthLevel.Ok, HealthFinding.LogReady),
        new(HealthSubject.SunshineSettings, HealthLevel.Ok, HealthFinding.SettingsReady),
        new(HealthSubject.Controller, HealthLevel.Ok, HealthFinding.ControllerReady),
        new(HealthSubject.SunshineApps, HealthLevel.Ok, HealthFinding.AppsReady),
        new(HealthSubject.Playnite, HealthLevel.Ok, HealthFinding.PlayniteReady),
        new(HealthSubject.Extension, HealthLevel.Ok, HealthFinding.ExtensionReady),
        new(HealthSubject.Rtss, HealthLevel.Ok, HealthFinding.RtssReady, Detail: "7.3.7"),
        new(HealthSubject.Administrator, HealthLevel.Info, HealthFinding.AdministratorOptional, HealthFix.AllowAdministrator),
        new(HealthSubject.Video, HealthLevel.Ok, HealthFinding.VideoReady, Detail: "AMD Radeon RX 9070 XT"),
        new(HealthSubject.Hdr, HealthLevel.Info, HealthFinding.HdrOff),
        new(HealthSubject.Windows, HealthLevel.Ok, HealthFinding.WindowsReady),
    ];

    private static readonly HealthItem _rtssClosed = new(HealthSubject.Rtss, HealthLevel.Attention, HealthFinding.RtssClosed, HealthFix.StartRtss);

    private static readonly string[] _labels = ["Install", "Update", "Fix", "See", "Allow", "OpenPage", "OpenPlaynite", "OpenUpdate"];

    private static readonly Size _tallWindow = new(1240, 1500);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "shtests", Guid.NewGuid().ToString("N"));
    private readonly FakeMainWindowEnvironment _environment = new();
    private readonly List<HealthItem> _fixed = [];
    private HealthItem[] _found = _ready;
    private TaskCompletionSource<HealthAnswer>? _working;
    private bool _streamOn;

    public HealthPageTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task With_the_switch_off_the_menu_has_no_such_page() => await WithHostAsync(switchOn: false, host =>
    {
        Sta.Run(() => IsShown(PageLayout.Open(host, _environment, "Panel"), "NavHealth")).ShouldBeFalse();
        host.CheckHealth();
        host.Health!.State.Items.ShouldBeNull();
        return Task.CompletedTask;
    });

    // The buttons of the page lead to those two cards, so their own switches cannot take them away.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_switch_keeps_the_two_cards_it_needs_on(bool switchOn) => await WithHostAsync(switchOn, async host =>
    {
        await host.UpdateSettingsAsync(
            settings => settings with { Features = settings.Features.With(FeatureCatalog.ComponentsKey, false).With(FeatureCatalog.SunshineSetupKey, false) },
            TestContext.Current.CancellationToken);
        host.Components!.Look();
        host.Sunshine!.Look();

        var shown = Sta.Run(() =>
        {
            var content = PageLayout.Open(host, _environment, "General");
            return (Components: IsShown(content, "ComponentsPanel"), Sunshine: IsShown(content, "SunshinePanel"));
        });

        shown.ShouldBe((switchOn, switchOn));
    });

    [Fact]
    public async Task Everything_right_says_so_and_leaves_no_number_on_the_menu() => await WithHostAsync(switchOn: true, async host =>
    {
        See(host).ShouldSatisfyAllConditions(
            seen => seen.Sentence.ShouldBe("Checking the PC…"),
            seen => seen.IsLooking.ShouldBeTrue());
        await host.Health!.CheckAsync(CancellationToken.None);

        var page = See(host);

        page.Sentence.ShouldBe("Nothing needs attention.");
        page.IsLooking.ShouldBeFalse();
        page.Badge.ShouldBeNull();
        page.Callout.ShouldBeNull();
        page.Lines.Length.ShouldBe(12);
        page.Lines[0].ShouldBe("Sunshine | Version 2026.914.233613, installed. | OK");
        page.Lines[5].ShouldBe("Playnite | Installed. | OK", "without a version that could be read");
        page.Lines[8].ShouldBe("Administrator games | Optional. Lets you close and pause, with the controller, games that run as administrator. | [Allow]");
        page.Lines[10].ShouldStartWith("HDR | There is a screen with HDR");
        page.Lines[10].ShouldNotContain("OK");
    });

    [Fact]
    public async Task What_is_wrong_is_told_on_top_and_fixed_with_a_click() => await WithHostAsync(switchOn: true, async host =>
    {
        _found = With(_rtssClosed);
        await host.Health!.CheckAsync(CancellationToken.None);
        var page = See(host);
        page.Badge.ShouldBe("1");
        page.Callout.ShouldBe("1 item needs attention | RTSS: RTSS is closed. Without it, the FPS limit of the profile is not applied. | [Fix]");
        page.Sentence.ShouldBeNull();
        page.Lines[7].ShouldEndWith(" | [Fix]");

        _working = new TaskCompletionSource<HealthAnswer>();
        Click(host, "HealthCalloutButton");
        await Eventually(() => _fixed.Count == 1);
        _fixed.ShouldBe([_rtssClosed]);
        page = See(host);
        page.Lines[7].ShouldEndWith(" | One moment. If Windows asks for permission, choose \"Yes\". | (Fix)");
        page.Lines[8].ShouldEndWith(" | (Allow)", customMessage: "the others wait");

        _found = _ready;
        _working.SetResult(HealthAnswer.None);
        await Eventually(() => host.Health.State is { Fixing: null, Attention.Count: 0 });
        See(host).Badge.ShouldBeNull();
    });

    [Fact]
    public async Task A_fix_that_did_not_work_says_why_on_its_line() => await WithHostAsync(switchOn: true, async host =>
    {
        _found = With(_rtssClosed);
        _working = new TaskCompletionSource<HealthAnswer>();
        _working.SetResult(HealthAnswer.RtssDidNotOpen);

        await host.Health!.FixAsync(_rtssClosed, CancellationToken.None);

        See(host).Lines[7].ShouldEndWith(" | RTSS did not open. Open it from the Start menu. | [Fix]");
    });

    // E5f.
    [Fact]
    public async Task The_assistant_opens_once_from_here() => await WithHostAsync(switchOn: true, host =>
    {
        Sta.Run(() =>
        {
            var content = PageLayout.Open(host, _environment, "Health");
            IsShown(content, "AssistantButton").ShouldBeTrue();
            Press(content, "AssistantButton");
            Press(content, "AssistantButton");
            var window = _environment.Windows.ShouldHaveSingleItem().ShouldBeOfType<AssistantWindow>();
            window.Close();
            Press(content, "AssistantButton");
            _environment.Windows.Count.ShouldBe(2, "the one before was closed");
            IsShown(PageLayout.Open(host, _environment, "General"), "AssistantButton").ShouldBeFalse();
            return true;
        });
        return Task.CompletedTask;
    });

    // E5g: the first time, over the window the person has just opened; the button counts as that time too.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_assistant_opens_by_itself_only_once(bool byTheButton) => await WithHostAsync(switchOn: true, host =>
    {
        Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            _streamOn = false;
            var window = new MainWindow(host, _environment);
            if (byTheButton)
            {
                Press((FrameworkElement)window.Content, "AssistantButton");
            }

            window.OpenAssistantOnce();
            window.OpenAssistantOnce();
            var assistant = _environment.Windows.ShouldHaveSingleItem().ShouldBeOfType<AssistantWindow>();
            string subtitle = ((TextBlock)assistant.FindName("Subtitle")).Text;
            subtitle.StartsWith("First time", StringComparison.Ordinal).ShouldBe(!byTheButton);
            assistant.Close();
            window.OpenAssistantOnce();
            _environment.Windows.Count.ShouldBe(1);
            return true;
        });
        host.OpensAssistantAlone.ShouldBeFalse();
        File.Exists(Path.Combine(_folder, "state", "assistant-opened")).ShouldBeTrue("the next time the app starts, it does not open either");
        return Task.CompletedTask;
    });

    [Fact]
    public async Task With_the_switch_off_the_assistant_does_not_open_by_itself() => await WithHostAsync(switchOn: false, host =>
    {
        host.OpensAssistantAlone.ShouldBeFalse();
        return Task.CompletedTask;
    });

    [Fact]
    public async Task During_a_stream_the_page_waits() => await WithHostAsync(switchOn: true, async host =>
    {
        _found = With(_rtssClosed);
        await host.Health!.CheckAsync(CancellationToken.None);
        _streamOn = true;
        await host.Health.CheckAsync(CancellationToken.None);

        var page = See(host);

        page.Sentence.ShouldBe("A stream is on. The PC is checked again when it ends.");
        page.Callout.ShouldNotBeNull();
        page.Lines.Length.ShouldBe(12);
    });

    [Theory]
    [InlineData(HealthFix.OpenSunshinePage, "OpenLink https://localhost:47990/")]
    [InlineData(HealthFix.OpenWindowsUpdate, "OpenLink ms-settings:windowsupdate")]
    public async Task A_button_that_leads_somewhere_only_opens_it(HealthFix fix, string expected) => await WithHostAsync(switchOn: true, async host =>
    {
        _found = [new HealthItem(HealthSubject.Windows, HealthLevel.Attention, HealthFinding.WindowsOld, fix)];
        await host.Health!.CheckAsync(CancellationToken.None);

        Click(host, "HealthCalloutButton");

        _environment.Calls.ShouldBe([expected]);
        _fixed.ShouldBeEmpty();
    });

    // P8: what changes in Sunshine is seen before and after, on its card.
    [Fact]
    public async Task The_changes_of_Sunshine_are_shown_on_their_card() => await WithHostAsync(switchOn: true, async host =>
    {
        _found = [new HealthItem(HealthSubject.SunshineSettings, HealthLevel.Attention, HealthFinding.SettingsToChange, HealthFix.SetUpSunshine)];
        await host.Health!.CheckAsync(CancellationToken.None);

        bool general = Sta.Run(() =>
        {
            var content = PageLayout.Open(host, _environment, "Health");
            Press(content, "HealthCalloutButton");
            return IsShown(content, "GeneralCard") && !IsShown(content, "HealthCard");
        });

        general.ShouldBeTrue();
        _fixed.ShouldBeEmpty();
    });

    [Fact]
    public async Task The_same_lines_are_only_filled_again_so_the_keyboard_stays() => await WithHostAsync(switchOn: true, async host =>
    {
        _found = With(_rtssClosed);
        await host.Health!.CheckAsync(CancellationToken.None);

        (bool same, string name) = Sta.Run(() =>
        {
            var content = PageLayout.Open(host, _environment, "Health");
            var before = Buttons(content)[7];
            _found = _ready;
            host.Health.CheckAsync(CancellationToken.None).GetAwaiter().GetResult();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); // what the check asked of the screen
            return (ReferenceEquals(before, Buttons(content)[7]) && before.Visibility == Visibility.Collapsed, AutomationProperties.GetName(before));
        });

        same.ShouldBeTrue();
        name.ShouldBe("Fix RTSS", "a list of buttons called Fix would say nothing to who does not see the line");
    });

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void Every_line_answer_and_button_has_its_text(string language)
    {
        string[] keys =
        [
            .. Enum.GetNames<HealthSubject>().Select(name => "Subject." + name),
            .. Enum.GetNames<HealthFinding>().Select(name => "Finding." + name),
            .. Enum.GetNames<HealthAnswer>().Where(name => name != nameof(HealthAnswer.None)).Select(name => "Answer." + name),
            .. _labels.Select(name => "Do." + name),
        ];

        var missing = Sta.Run(() =>
        {
            Sta.UseTexts(longer: false, language);
            try
            {
                return keys.Where(key => System.Windows.Application.Current.TryFindResource("Health." + key) is not string).ToArray();
            }
            finally
            {
                Sta.UseTexts(longer: false);
            }
        });

        missing.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("attention", "Dark")]
    [InlineData("attention", "Light")]
    [InlineData("attention", "Dark", 144)]
    [InlineData("attention", "Light", 144)]
    [InlineData("ready", "Dark")]
    [InlineData("ready", "Light")]
    [InlineData("looking", "Dark")]
    [InlineData("looking", "Light")]
    public async Task The_page_matches_its_reference_picture(string state, string theme, int dpi = 96) => await WithHostAsync(switchOn: true, async host =>
    {
        _found = state == "ready" ? _ready : With(
            _rtssClosed,
            new HealthItem(HealthSubject.Controller, HealthLevel.Attention, HealthFinding.ControllerOld, HealthFix.InstallProgram, ComponentId.ViGEmBus, "1.21.442"),
            new HealthItem(HealthSubject.Extension, HealthLevel.Unknown, HealthFinding.ExtensionUnknown));
        if (state != "looking")
        {
            await host.Health!.CheckAsync(CancellationToken.None);
        }

        string? problem = Sta.Run(() =>
        {
            var content = PageLayout.Open(host, _environment, "Health", theme);
            content.Measure(_tallWindow);
            content.Arrange(new Rect(_tallWindow));
            content.UpdateLayout();
            return ReferencePictures.Compare($"main-health-{state}-{theme.ToLowerInvariant()}-{dpi * 100 / 96}", PageLayout.Picture(content, dpi));
        });

        (problem ?? string.Empty).ShouldBeEmpty();
    });

    // ADR 0048, L2: the same rules every other page goes by, with every finding there is on the lines.
    [Fact]
    public async Task No_finding_is_cut_or_too_faint_in_any_language() => await WithHostAsync(switchOn: true, async host =>
    {
        List<string> broken = [];
        foreach (var finding in Enum.GetValues<HealthFinding>())
        {
            _found = [new HealthItem(HealthSubject.SunshineSettings, HealthLevel.Attention, finding, HealthFix.OpenWindowsUpdate, Detail: "2026.914.233613")];
            await host.Health!.CheckAsync(CancellationToken.None);
            broken.AddRange(Sta.Run(() =>
            {
                List<string> found = [];
                try
                {
                    foreach ((bool longer, string language) in new[] { (false, "pt-BR"), (true, "en") })
                    {
                        Sta.UseTexts(longer, language);
                        found.AddRange(VisualRules.ClippedTexts(PageLayout.Open(host, _environment, "Health")));
                    }
                }
                finally
                {
                    Sta.UseTexts(longer: false);
                }

                return found.Select(text => $"{finding}: {text}");
            }));
        }

        broken.ShouldBeEmpty();
    });

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task The_page_follows_the_visual_rules(string theme) => await WithHostAsync(switchOn: true, async host =>
    {
        _found = With(_rtssClosed);
        await host.Health!.CheckAsync(CancellationToken.None);

        string[] broken = Sta.Run(() =>
        {
            var content = PageLayout.Open(host, _environment, "Health", theme);
            return (string[])
            [
                .. VisualRules.SmallTargets(content, VisualRules.MinimumTarget),
                .. VisualRules.UnnamedTargets(content),
                .. VisualRules.FocusJumpsBack(content),
                .. VisualRules.FaintTexts(content),
            ];
        });

        broken.ShouldBeEmpty();
    });

    /// <summary>The page with everything right, except these.</summary>
    private static HealthItem[] With(params HealthItem[] others) =>
        [.. _ready.Select(item => others.FirstOrDefault(other => other.Subject == item.Subject) ?? item)];

    private Seen See(AppHost host) => Sta.Run(() =>
    {
        var content = PageLayout.Open(host, _environment, "Health");
        return new Seen(
            IsShown(content, "HealthBadge") ? TextOf(content, "HealthBadgeText") : null,
            IsShown(content, "HealthCallout")
                ? $"{TextOf(content, "HealthCalloutTitle")} | {TextOf(content, "HealthCalloutText")} | {Describe((Button)content.FindName("HealthCalloutButton"))}"
                : null,
            IsShown(content, "HealthNews") ? TextOf(content, "HealthSentence") : null,
            [.. Rows(content).Select(Describe)],
            IsShown(content, "HealthNews") && IsShown(content, "HealthRing"));
    });

    private static string Describe(DockPanel row)
    {
        var texts = row.Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().Where(text => text.Visibility == Visibility.Visible).Select(text => text.Text);
        var button = row.Children.OfType<Button>().Single();
        string? ready = row.Children.OfType<Border>().Last() is { Visibility: Visibility.Visible, Child: TextBlock chip } ? chip.Text : null;
        string? action = button.Visibility == Visibility.Visible ? Describe(button) : null;
        return string.Join(" | ", texts.Concat(new[] { ready, action }.OfType<string>()));
    }

    /// <summary>In brackets when it can be clicked.</summary>
    private static string Describe(Button button) => button.IsEnabled ? $"[{button.Content}]" : $"({button.Content})";

    private static List<DockPanel> Rows(FrameworkElement content) =>
        [.. ((StackPanel)content.FindName("HealthList")).Children.OfType<Border>().Select(row => (DockPanel)row.Child)];

    private static List<Button> Buttons(FrameworkElement content) => [.. Rows(content).Select(row => row.Children.OfType<Button>().Single())];

    private static string TextOf(FrameworkElement content, string name) => ((TextBlock)content.FindName(name)).Text;

    private static bool IsShown(FrameworkElement content, string name) => ((UIElement)content.FindName(name)).Visibility == Visibility.Visible;

    private static void Press(FrameworkElement content, string button) => ((Button)content.FindName(button)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private void Click(AppHost host, string button) => Sta.Run(() =>
    {
        Press(PageLayout.Open(host, _environment, "Health"), button);
        return true;
    });

    private async Task WithHostAsync(bool switchOn, Func<AppHost, Task> check)
    {
        var settings = AppSettings.CreateDefault();
        var host = await AppHost.StartOfflineAsync(settings with { Features = settings.Features.With(FeatureCatalog.SetupAssistantKey, switchOn) }, _folder);
        try
        {
            // Only the checks of the test change what is shown: the one the page itself asks for finds the same.
            host.UseHealth(new HealthService(
                _ => Task.FromResult<IReadOnlyList<HealthItem>>(_found),
                (item, _) =>
                {
                    _fixed.Add(item);
                    return _working?.Task ?? Task.FromResult(HealthAnswer.None);
                },
                () => _streamOn,
                TimeProvider.System,
                new NullDiagnosticLog()));
            FakeInstalled installed = [];
            var installer = new FakeInstaller(installed);
            FakeSunshine sunshine = new(string.Empty);
            host.UseComponents(installed, new FakeDownloads(), installer, installer, new FakePcSetup(installer, sunshine), () => _streamOn);
            host.UseSunshine(sunshine, @"C:\bin", () => true, () => _streamOn);
            host.UseAssistant((_, _) => Task.FromResult(HealthAnswer.None), new WindowsStartupRegistration(@"Software\GameStreamingHelper.Tests\none", "app"), () => null, () => [], () => _streamOn);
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

    private sealed record Seen(string? Badge, string? Callout, string? Sentence, string[] Lines, bool IsLooking);
}
