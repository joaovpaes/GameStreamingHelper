using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E5d (ADR 0027): the window of the assistant, from what is on the PC to what would change, over a made-up PC.</summary>
[Collection(Sta.Collection)]
public sealed class AssistantWindowTests : IDisposable
{
    private const string Programs = @"C:\Users\Someone\AppData\Local\GameStreamingHelper\bin";

    /// <summary>Tall enough for the longest step, so the pictures have all of it.</summary>
    private static readonly Size _tallWindow = new(1000, 1500);

    private static readonly HealthItem[] _cleanPc =
    [
        new(HealthSubject.Sunshine, HealthLevel.Attention, HealthFinding.SunshineMissing, HealthFix.InstallProgram, ComponentId.Sunshine),
        new(HealthSubject.Controller, HealthLevel.Attention, HealthFinding.ControllerMissing, HealthFix.InstallProgram, ComponentId.ViGEmBus),
        new(HealthSubject.Playnite, HealthLevel.Attention, HealthFinding.PlayniteMissing, HealthFix.InstallProgram, ComponentId.Playnite),
        new(HealthSubject.Rtss, HealthLevel.Info, HealthFinding.RtssOptional),
        new(HealthSubject.Hdr, HealthLevel.Info, HealthFinding.HdrOff),
        new(HealthSubject.Windows, HealthLevel.Ok, HealthFinding.WindowsReady),
    ];

    private static readonly string[] _buttons = ["AgainButton", "BackButton", "GoOnButton"];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "shtests", Guid.NewGuid().ToString("N"));
    private readonly FakeMainWindowEnvironment _environment = new();
    private readonly FakeInstalled _installed = [];
    private readonly FakeDownloads _downloads = new();
    private readonly FakeSunshine _sunshine = new(Programs) { IsInstalled = false, HasViGEmBus = false };
    private IReadOnlyList<HealthItem> _found = _cleanPc;
    private bool _startsWithWindows;
    private bool _streamOn;

    public AssistantWindowTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task The_first_step_shows_what_was_found_and_only_then_goes_on() => await WithAssistantAsync(async (host, assistant) =>
    {
        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Chip.ShouldBe("Step 1 of 5"),
            seen => seen.Lead.ShouldStartWith("Looking for"),
            seen => seen.Rows.ShouldBe(0),
            seen => seen.Buttons.ShouldBe(["[Check again]", "(Continue)"]));

        await assistant.LookAsync(CancellationToken.None);

        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Lead.ShouldStartWith("This is what the app found"),
            seen => seen.Foot.ShouldBe("Read only: nothing was changed."),
            seen => seen.Rows.ShouldBe(_cleanPc.Length),
            seen => seen.Buttons.ShouldBe(["[Check again]", "[Continue]"]));
    });

    // P1, P13.
    [Fact]
    public async Task With_a_stream_it_says_why_it_waits() => await WithAssistantAsync(async (host, assistant) =>
    {
        _streamOn = true;
        await assistant.LookAsync(CancellationToken.None);

        var seen = See(host, assistant);
        seen.Lead.ShouldStartWith("There is a stream right now");
        seen.Buttons.ShouldBe(["[Check again]", "(Continue)"]);
    });

    [Fact]
    public async Task What_the_app_needs_cannot_be_left_out_and_the_rest_can() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, SetupStep.Components);
        Sta.Run(() => Toggles(Open(host, assistant)).Select(toggle => (Name(toggle), toggle.IsChecked == true, toggle.IsEnabled)).ToArray()).ShouldBe(
        [
            ("Playnite", true, false),
            ("Sunshine", true, false),
            ("Virtual controller (ViGEmBus)", true, false),
            ("This app's extension for Playnite", true, false),
            ("RTSS", true, true),
        ]);

        Sta.Run(() => Toggles(Open(host, assistant))[^1].IsChecked = false);

        assistant.State.Work!.Pieces.Select(piece => piece.Id).ShouldNotContain(SetupPieces.Rtss);
        See(host, assistant).Buttons.ShouldBe(["[Back]", "[Continue]"]);
    });

    [Fact]
    public async Task The_proposal_counts_what_is_left_chosen() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, SetupStep.Propose);

        // 5 pieces, 3 options of Sunshine, the log and the start with Windows.
        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Buttons.ShouldBe(["[Back]", "(Apply 10 changes)"]),
            seen => seen.AsksForAdministrator.ShouldBeTrue());

        Sta.Run(() =>
        {
            foreach (var toggle in Toggles(Open(host, assistant)))
            {
                toggle.IsChecked = false;
            }

            return true;
        });

        assistant.State.Work!.Sunshine.ShouldBeEmpty();
        assistant.State.Work.Settings.ShouldBeEmpty();
        See(host, assistant).Buttons.ShouldBe(["[Back]", "(Apply 5 changes)"]);
    });

    [Fact]
    public async Task On_a_ready_PC_there_is_nothing_to_change() => await WithAssistantAsync(async (host, assistant) =>
    {
        MakeReady();
        await GoToAsync(assistant, SetupStep.Components);
        Sta.Run(() => Toggles(Open(host, assistant)).Select(toggle => toggle.Visibility).ToArray()).ShouldAllBe(shown => shown == Visibility.Hidden);

        assistant.GoOn();

        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Lead.ShouldStartWith("There is nothing to change"),
            seen => seen.Rows.ShouldBe(0),
            seen => seen.AsksForAdministrator.ShouldBeFalse());
    });

    [Fact]
    public async Task The_buttons_lead_from_step_to_step() => await WithAssistantAsync(async (host, assistant) =>
    {
        await assistant.LookAsync(CancellationToken.None);

        Sta.Run(() =>
        {
            var content = Open(host, assistant);
            Press(content, "GoOnButton");
            Press(content, "GoOnButton");
            assistant.State.Step.ShouldBe(SetupStep.Propose);
            Press(content, "BackButton");
            assistant.State.Step.ShouldBe(SetupStep.Components);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            ((TextBlock)content.FindName("StepChipText")).Text.ShouldBe("Step 2 of 5", "the window follows by itself");
            return true;
        });
    });

    [Theory]
    [InlineData(SetupStep.Detect, "Dark")]
    [InlineData(SetupStep.Detect, "Light")]
    [InlineData(SetupStep.Components, "Dark")]
    [InlineData(SetupStep.Components, "Light")]
    [InlineData(SetupStep.Propose, "Dark")]
    [InlineData(SetupStep.Propose, "Light")]
    public async Task Each_step_matches_its_reference_picture(SetupStep step, string theme) => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, step);

        string? problem = Sta.Run(() =>
        {
            var content = Open(host, assistant, theme);
            var picture = new RenderTargetBitmap((int)_tallWindow.Width, (int)_tallWindow.Height, 96, 96, PixelFormats.Pbgra32);
            picture.Render(content);
            picture.Freeze();
            return ReferencePictures.Compare($"assistant-{step.ToString().ToLowerInvariant()}-{theme.ToLowerInvariant()}-100", picture);
        });

        (problem ?? string.Empty).ShouldBeEmpty();
    });

    // ADR 0048, L2: the rules every other screen goes by, also with texts 40% longer.
    [Theory]
    [InlineData(SetupStep.Detect)]
    [InlineData(SetupStep.Components)]
    [InlineData(SetupStep.Propose)]
    public async Task Each_step_follows_the_visual_rules(SetupStep step) => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, step);

        string[] broken = Sta.Run(() =>
        {
            List<string> found = [];
            try
            {
                foreach ((bool longer, string language, string theme) in new[] { (false, "pt-BR", "Dark"), (true, "en", "Light") })
                {
                    Sta.UseTexts(longer, language);
                    var content = Open(host, assistant, theme);
                    found.AddRange(VisualRules.ClippedTexts(content));
                    found.AddRange(VisualRules.SmallTargets(content, VisualRules.MinimumTarget));
                    found.AddRange(VisualRules.UnnamedTargets(content));
                    found.AddRange(VisualRules.FocusJumpsBack(content));
                    found.AddRange(VisualRules.FaintTexts(content));
                }
            }
            finally
            {
                Sta.UseTexts(longer: false);
            }

            return found.ToArray();
        });

        broken.ShouldBeEmpty();
    });

    private void MakeReady()
    {
        foreach (var component in ApprovedComponents.All)
        {
            _installed[component.Id] = new InstalledComponent(component.Version);
        }

        _sunshine.IsInstalled = true;
        _sunshine.HasViGEmBus = true;
        _startsWithWindows = true;
        _found = [new(HealthSubject.Extension, HealthLevel.Ok, HealthFinding.ExtensionReady)];
    }

    private static async Task GoToAsync(SetupAssistant assistant, SetupStep step)
    {
        await assistant.LookAsync(CancellationToken.None);
        while (assistant.State.Step < step)
        {
            assistant.GoOn();
        }
    }

    private FrameworkElement Open(AppHost host, SetupAssistant assistant, string theme = "Dark")
    {
        Sta.UseTheme(theme);
        var content = (FrameworkElement)new AssistantWindow(host, _environment, assistant).Content;
        content.Measure(_tallWindow);
        content.Arrange(new Rect(_tallWindow));
        content.UpdateLayout();
        return content;
    }

    private Seen See(AppHost host, SetupAssistant assistant) => Sta.Run(() =>
    {
        var content = Open(host, assistant);
        string[] buttons = [.. _buttons.Select(name => (Button)content.FindName(name))
            .Where(button => button.Visibility == Visibility.Visible).Select(button => button.IsEnabled ? $"[{button.Content}]" : $"({button.Content})")];
        return new Seen(
            TextOf(content, "StepChipText"),
            TextOf(content, "BodyLead"),
            TextOf(content, "FootText"),
            ((StackPanel)content.FindName("Body")).Children.OfType<Border>().Count(),
            buttons,
            ((UIElement)content.FindName("AdministratorCallout")).Visibility == Visibility.Visible);
    });

    private static List<CheckBox> Toggles(DependencyObject root)
    {
        List<CheckBox> found = [];
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is CheckBox toggle)
            {
                found.Add(toggle);
            }
            else
            {
                found.AddRange(Toggles(child));
            }
        }

        return found;
    }

    private static string Name(CheckBox toggle) => AutomationProperties.GetName(toggle);

    private static string TextOf(FrameworkElement content, string name) => ((TextBlock)content.FindName(name)).Text;

    private static void Press(FrameworkElement content, string button) => ((Button)content.FindName(button)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private async Task WithAssistantAsync(Func<AppHost, SetupAssistant, Task> check)
    {
        var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        try
        {
            host.UseComponents(_installed, _downloads, new FakeInstaller(_installed), new FakeInstaller(_installed), () => _streamOn);
            host.UseSunshine(_sunshine, Programs, () => true, () => _streamOn);
            using var health = new HealthService(
                _ => Task.FromResult(_found), (_, _) => Task.FromResult(HealthAnswer.None), () => _streamOn, TimeProvider.System, new NullDiagnosticLog());
            await check(host, new SetupAssistant(health, host.Components!, host.Sunshine!, () => _startsWithWindows, TimeProvider.System));
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    private sealed record Seen(string Chip, string Lead, string Foot, int Rows, string[] Buttons, bool AsksForAdministrator);
}
