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
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Setup;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Startup;
using GameStreamingHelper.Infrastructure.Sunshine;
using GameStreamingHelper.Protocol;
using Microsoft.Win32;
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

    /// <summary>Tall enough for every step but the proposal, so the pictures have all of it.</summary>
    private static readonly Size _tallWindow = new(1000, 1500);

    /// <summary>The same for the proposal, the longest step.</summary>
    private static readonly Size _tallestWindow = new(1000, 1750);

    /// <summary>The size it opens with.</summary>
    private static readonly Size _window = new(1000, 800);

    private static readonly HealthItem[] _cleanPc =
    [
        new(HealthSubject.Sunshine, HealthLevel.Attention, HealthFinding.SunshineMissing, HealthFix.InstallProgram, ComponentId.Sunshine),
        new(HealthSubject.Controller, HealthLevel.Attention, HealthFinding.ControllerMissing, HealthFix.InstallProgram, ComponentId.ViGEmBus),
        new(HealthSubject.Playnite, HealthLevel.Attention, HealthFinding.PlayniteMissing, HealthFix.InstallProgram, ComponentId.Playnite),
        new(HealthSubject.Rtss, HealthLevel.Info, HealthFinding.RtssOptional),
        new(HealthSubject.Hdr, HealthLevel.Info, HealthFinding.HdrOff),
        new(HealthSubject.Windows, HealthLevel.Ok, HealthFinding.WindowsReady),
    ];

    private static readonly HealthItem[] _almostReady =
    [
        new(HealthSubject.Sunshine, HealthLevel.Ok, HealthFinding.SunshineReady, Detail: "2026.914.233613"),
        new(HealthSubject.SunshineApps, HealthLevel.Attention, HealthFinding.AppsMissing),
        new(HealthSubject.Rtss, HealthLevel.Info, HealthFinding.RtssOptional),
    ];

    private static readonly string[] _buttons = ["AgainButton", "BackButton", "GoOnButton"];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "shtests", Guid.NewGuid().ToString("N"));
    private readonly FakeMainWindowEnvironment _environment = new();
    private readonly FakeInstalled _installed = [];
    private readonly FakeDownloads _downloads = new();
    private readonly FakeSunshine _sunshine = new(Programs) { IsInstalled = false, HasViGEmBus = false };
    private IReadOnlyList<HealthItem> _found = _cleanPc;
    private readonly string _key = @"Software\GameStreamingHelper.Tests\" + Guid.NewGuid().ToString("N");
    private readonly WindowsStartupRegistration _startup;
    private readonly List<HealthFix> _fixed = [];
    private HealthAnswer _fixAnswer;
    private Resolution? _screen = new(2560, 1440);
    private bool _streamOn;

    public AssistantWindowTests()
    {
        Directory.CreateDirectory(_folder);
        _startup = new WindowsStartupRegistration(_key, "app", _key);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        Registry.CurrentUser.DeleteSubKeyTree(_key, throwOnMissingSubKey: false);
    }

    [Fact]
    public async Task The_first_step_shows_what_was_found_and_only_then_goes_on() => await WithAssistantAsync(async (host, assistant) =>
    {
        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Chip.ShouldBe("Step 1 of 5"),
            seen => seen.Lead.ShouldStartWith("Looking for"),
            seen => seen.IsLooking.ShouldBeTrue(),
            seen => seen.Rows.ShouldBe(0),
            seen => seen.Buttons.ShouldBe(["[Check again]", "(Continue)"]));

        await assistant.LookAsync(CancellationToken.None);

        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Lead.ShouldStartWith("This is what the app found"),
            seen => seen.IsLooking.ShouldBeFalse(),
            seen => seen.Foot.ShouldBe("Read only: nothing was changed."),
            seen => seen.Rows.ShouldBe(_cleanPc.Length),
            seen => seen.HasBar.ShouldBeFalse(),
            seen => seen.Buttons.ShouldBe(["[Check again]", "[Continue]"]));
    });

    // E40, ADR 0052: the limit is told before anything is chosen, and again when all is done, without holding anyone.
    [Theory]
    [InlineData("en", "What Game Streaming Helper does and what is up to you", "It does not set up your games.", "Only the fine tuning is left", "Per-game-tuning")]
    [InlineData("pt-BR", "O que o Game Streaming Helper faz e o que fica com você", "Ele não configura os jogos.", "Falta só o ajuste fino", "Ajuste-por-jogo")]
    public async Task It_tells_what_is_up_to_the_person_first_and_last(string language, string first, string limit, string last, string page) =>
        await WithAssistantAsync(async (host, assistant) =>
        {
            MakeReady();
            await assistant.LookAsync(CancellationToken.None);
            var start = Guide(host, assistant, language);
            await GoToAsync(assistant, SetupStep.Components);
            var middle = Guide(host, assistant, language);
            await GoToAsync(assistant, SetupStep.Check);
            await assistant.FinishAsync(CancellationToken.None);
            var end = Guide(host, assistant, language);

            start.ShouldSatisfyAllConditions(
                seen => seen.IsShown.ShouldBeTrue(),
                seen => seen.Title.ShouldBe(first),
                seen => seen.Text.ShouldContain(limit),
                seen => seen.CanGoOn.ShouldBeTrue("it is a notice, not a question"));
            middle.IsShown.ShouldBeFalse();
            end.ShouldSatisfyAllConditions(
                seen => seen.IsShown.ShouldBeTrue(),
                seen => seen.Title.ShouldBe(last),
                seen => seen.CanGoOn.ShouldBeTrue());
            _environment.Calls.ShouldBe(Enumerable.Repeat("OpenLink https://github.com/joaovpaes/GameStreamingHelper/wiki/" + page, 2));
        });

    // P1, P13.
    [Fact]
    public async Task With_a_stream_it_says_why_it_waits() => await WithAssistantAsync(async (host, assistant) =>
    {
        _streamOn = true;
        await assistant.LookAsync(CancellationToken.None);

        var seen = See(host, assistant);
        seen.Lead.ShouldStartWith("There is a stream right now");
        seen.IsLooking.ShouldBeFalse("it waits: nothing is being looked for");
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

    // E20 (page 19 of the prototype): the license, where it comes from and what will be done; what is there is in green.
    [Fact]
    public async Task Each_program_says_where_it_comes_from_and_what_will_be_done() => await WithAssistantAsync(async (host, assistant) =>
    {
        _installed[ComponentId.Rtss] = new InstalledComponent(ApprovedComponents.Rtss.Version);
        await GoToAsync(assistant, SetupStep.Components);

        (string[] chips, bool[] green, string[] groups) = Sta.Run(() =>
        {
            var content = Open(host, assistant);
            var body = (StackPanel)content.FindName("Body");
            var rows = body.Children.OfType<Border>().Select(box => (DockPanel)box.Child).ToArray();
            var ready = (Brush)content.FindResource("Brush.AccentText");
            return (
                rows.Select(row => string.Join(" | ", TextsUnder(row.Children.OfType<StackPanel>().First()))).ToArray(),
                rows.Select(row => RowParts.IconOf(row.Children.OfType<Border>().Single()).Fill == ready).ToArray(),
                body.Children.OfType<TextBlock>().Select(group => $"{group.Text} ({System.Windows.Automation.AutomationProperties.GetName(group)})").ToArray());
        });

        chips.ShouldBe(["MIT | GitHub | Install", "GPL-3.0 | GitHub | Install", "BSD-3 | GitHub | Install", "MIT | in this app | Install", "Freeware | Guru3D | Installed"]);
        green.ShouldBe([false, false, false, false, true]);
        groups.ShouldBe(["REQUIRED (Required)", "RECOMMENDED (Recommended)"], "a screen reader says the words, not the letters");
    });

    // E20 (page 22): the switch, the texts under it and the name of the change start at the same place.
    [Fact]
    public async Task The_switch_of_a_change_lines_up_with_its_texts() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, SetupStep.Propose);

        double[] apart = Sta.Run(() =>
        {
            var content = Open(host, assistant);
            return Toggles(content).Select(toggle =>
            {
                var hint = ((StackPanel)VisualTreeHelper.GetParent(toggle)).Children.OfType<TextBlock>().First();
                var track = (FrameworkElement)toggle.Template.FindName("Track", toggle);
                return Math.Abs(track.TranslatePoint(default, content).X - hint.TranslatePoint(default, content).X);
            }).ToArray();
        });

        apart.ShouldNotBeEmpty();
        apart.ShouldAllBe(gap => gap < 0.5);
    });

    [Fact]
    public async Task The_proposal_counts_what_is_left_chosen() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, SetupStep.Propose);

        // 5 pieces, the applications of Playnite and of the rescue mode with their commands and 3 options in Sunshine, the log and the start with Windows.
        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Buttons.ShouldBe(["[Back]", "[Apply 14 changes]"]),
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
        See(host, assistant).Buttons.ShouldBe(["[Back]", "[Apply 5 changes]"]);
    });

    [Fact]
    public async Task On_a_ready_PC_there_is_nothing_to_change() => await WithAssistantAsync(async (host, assistant) =>
    {
        MakeReady();
        _sunshine.Files = _sunshine.Files! with
        {
            Apps = SunshineSetup.Plan(string.Empty, """{"apps":[]}""", Programs, SunshineParts.App | SunshineParts.Rescue)!.Apps,
        };
        await GoToAsync(assistant, SetupStep.Components);
        Sta.Run(() => Toggles(Open(host, assistant)).Select(toggle => toggle.Visibility).ToArray()).ShouldAllBe(shown => shown == Visibility.Hidden);

        assistant.GoOn();

        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Lead.ShouldStartWith("There is nothing to change"),
            seen => seen.Rows.ShouldBe(0),
            seen => seen.AsksForAdministrator.ShouldBeFalse(),
            seen => seen.Buttons.ShouldBe(["[Back]", "[Continue]"]));
    });

    [Fact]
    public async Task Apply_tells_how_far_each_thing_went() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, SetupStep.Propose);
        _downloads.Hold = new TaskCompletionSource();
        Sta.Run(() =>
        {
            Press(Open(host, assistant), "GoOnButton");
            return true;
        });
        await Eventually(() => assistant.State.Lines?[0].Status == SetupLineStatus.Working);

        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Title.ShouldBe("Applying"),
            seen => seen.Foot.ShouldBe("Do not close the app during this step."),
            seen => seen.HasBar.ShouldBeTrue(),
            seen => seen.Lines[0].ShouldBe("Install Playnite | Downloading " + ApprovedComponents.Playnite.Version + ": 0%"),
            seen => seen.Lines[^1].ShouldBe("Open with Windows | Waiting its turn"),
            seen => seen.Buttons.ShouldBe(["(Continue)"]));

        _downloads.Hold.SetResult();
        await Eventually(() => assistant.State.IsApplied);

        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Title.ShouldBe("Changes applied"),
            seen => seen.Lines.Length.ShouldBe(8),
            seen => seen.Lines.ShouldContain("Keep a copy and set up Sunshine | Done. Sunshine is set up. | [Undo]"),
            seen => seen.Lines[^1].ShouldBe("Open with Windows | Done"),
            seen => seen.Buttons.ShouldBe(["[Continue]"]));
        _startup.IsEnabled().ShouldBeTrue();
        _fixed.ShouldBe([HealthFix.InstallExtension, HealthFix.UseSunshineLog]);
    });

    [Fact]
    public async Task Undo_only_takes_back_the_changes_in_Sunshine() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, SetupStep.Apply);

        Sta.Run(() =>
        {
            Buttons(Open(host, assistant)).Single(button => button.IsVisible || button.Visibility == Visibility.Visible).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            return true;
        });
        await Eventually(() => assistant.State.Lines!.Any(line => line.Status == SetupLineStatus.Undone));

        See(host, assistant).Lines.ShouldContain("Keep a copy and set up Sunshine | Done. Sunshine is back to how it was before the changes of the app.");
    });

    [Fact]
    public async Task What_did_not_work_is_offered_again() => await WithAssistantAsync(async (host, assistant) =>
    {
        _fixAnswer = HealthAnswer.PlayniteOpen;
        await GoToAsync(assistant, SetupStep.Apply);
        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Title.ShouldBe("Part of it did not work"),
            seen => seen.Buttons.ShouldBe(["[Back]", "[Continue]"]));

        Sta.Run(() =>
        {
            Press(Open(host, assistant), "BackButton");
            return true;
        });
        await Eventually(() => assistant.State is { Step: SetupStep.Propose, Plan: not null, IsLooking: false });

        See(host, assistant).HasBar.ShouldBeFalse();
    });

    // E5g. The screens of the offline host are nobody's, so nothing of this PC changes.
    [Fact]
    public async Task The_screen_is_tried_and_the_person_says_whether_it_changed() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, SetupStep.Check);
        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Title.ShouldBe("Try it now"),
            seen => seen.HasBar.ShouldBeFalse(),
            seen => seen.Trial.ShouldBe("The screen will change for 10 seconds | The main screen goes to 1280 × 720 and comes back by itself. Your windows may move. | [Skip the test] | [Test]"),
            seen => seen.Buttons.ShouldBe(["[Back]", "(Finish)"]));

        PressIn(host, assistant, "TryButton");
        await Eventually(() => assistant.State.IsTrying);
        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Trial.ShouldStartWith("Testing now | The screen is at 1280 × 720 and comes back in "),
            seen => seen.Trial.ShouldEndWith(" s. | [Go back now]"),
            seen => seen.Buttons.ShouldBe(["(Finish)"]));

        PressIn(host, assistant, "StopButton");
        await Eventually(() => !assistant.State.IsTrying);
        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Trial.ShouldBe("Did the screen change and come back? | If it did, everything works. | [It did not] | [Yes, it did]"),
            seen => seen.Buttons.ShouldBe(["[Back]", "[Finish]"]));

        PressIn(host, assistant, "NotSeenButton");
        See(host, assistant).Trial.ShouldEndWith(" | [Test again]");

        PressIn(host, assistant, "GoOnButton");
        await Eventually(() => assistant.State.IsOver);
    });

    // E13h: the application it is going to make in Sunshine already gets the cover the person wants.
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task The_cover_of_Playnite_is_chosen_with_the_changes(string theme) => await WithAssistantAsync(withCovers: true, rescueOn: false, check: async (host, assistant) =>
    {
        await GoToAsync(assistant, SetupStep.Propose);
        int count = assistant.State.Work!.Count;

        string? problem = Sta.Run(() =>
        {
            var content = Open(host, assistant, theme, new Size(1000, 2400));
            var picker = ((StackPanel)content.FindName("Body")).Children.OfType<CoverPicker>().Single();
            var covers = picker.Children.OfType<Border>().Single();
            var list = ((StackPanel)covers.Child).Children.OfType<WrapPanel>().Single().Children.OfType<ListBox>().Single();
            list.SelectedIndex.ShouldBe(0);
            list.SelectedIndex = 1;
            assistant.State.Work!.Parts.HasFlag(SunshineParts.PlayniteGreen).ShouldBeTrue();
            assistant.State.Work.Count.ShouldBe(count, "it comes with the application");

            var makesIt = Toggles(content).Single(toggle => toggle.Tag is SunshineParts.App);
            makesIt.IsChecked = false;
            picker.Visibility.ShouldBe(Visibility.Collapsed);
            (assistant.State.Work!.Parts & SunshineCovers.All).ShouldBe(SunshineParts.None);
            makesIt.IsChecked = true;
            picker.Visibility.ShouldBe(Visibility.Visible);

            content.UpdateLayout();
            return ReferencePictures.Compare($"assistant-covers-{theme.ToLowerInvariant()}-100", PictureOf(picker, content));
        });

        (problem ?? string.Empty).ShouldBeEmpty();
    });

    private static CroppedBitmap PictureOf(FrameworkElement part, FrameworkElement content)
    {
        var all = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth), (int)Math.Ceiling(content.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        all.Render(content);
        Point corner = part.TranslatePoint(default, content);
        var picture = new CroppedBitmap(all, new Int32Rect((int)corner.X, (int)corner.Y, (int)Math.Ceiling(part.ActualWidth), (int)Math.Ceiling(part.ActualHeight)));
        picture.Freeze();
        return picture;
    }

    [Fact]
    public async Task A_screen_with_no_other_size_does_not_hold_anyone() => await WithAssistantAsync(async (host, assistant) =>
    {
        _screen = null;
        await GoToAsync(assistant, SetupStep.Check);

        var seen = See(host, assistant);
        seen.Trial.ShouldStartWith("There is no other resolution to test | ");
        seen.Trial.ShouldEndWith(" | [Skip the test]");
    });

    [Fact]
    public async Task The_conclusion_says_what_is_left_and_where_it_goes() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToAsync(assistant, SetupStep.Check);
        _found = _almostReady;
        PressIn(host, assistant, "SkipButton");
        await Eventually(() => assistant.State.IsOver);

        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Title.ShouldBe("Almost there"),
            seen => seen.Trial.ShouldBeNull(),
            seen => seen.Left.ShouldBe(["User and password of Sunshine", "Playnite in Sunshine"]),
            seen => seen.Rows.ShouldBe(0, "what makes Playnite nicer is in pairs"),
            seen => seen.Buttons.ShouldBe(["[Open the Health screen]"]));

        Sta.Run(() =>
        {
            var window = new AssistantWindow(host, _environment, assistant);
            var left = ((StackPanel)window.FindName("LeftList")).Children.OfType<Border>().First();
            ((DockPanel)left.Child).Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            window.LeavesTo.ShouldBeNull("closing it by the X leaves the main window as it is");
            Press((FrameworkElement)window.Content, "GoOnButton");
            window.LeavesTo.ShouldBe("Health");
            return true;
        });
        _environment.Calls.ShouldBe(["OpenLink https://localhost:47990/"]);
    });

    // E20 (page 25 of the prototype): the way out is only told where Moonlight has it, and what to look for is in bold.
    [Theory]
    [InlineData(false, "On your device, open Moonlight, choose this PC and then Playnite.", "Playnite")]
    [InlineData(
        true,
        "On your device, open Moonlight, choose this PC and then Playnite. If something gets stuck, choose Resgate (Rescue).",
        "Playnite, Resgate (Rescue)")]
    public async Task The_conclusion_tells_of_the_rescue_mode_when_it_is_there(bool isThere, string expected, string strong) =>
        await WithAssistantAsync(withCovers: true, rescueOn: isThere, check: async (host, assistant) =>
        {
            if (isThere)
            {
                _sunshine.Files = _sunshine.Files! with
                {
                    Apps = SunshineSetup.Plan(string.Empty, """{"apps":[]}""", Programs, SunshineParts.App | SunshineParts.Rescue)!.Apps,
                };
            }

            await GoToTheEndAsync(assistant, "end");

            (string lead, string bold, string tuning) = Sta.Run(() =>
            {
                var content = Open(host, assistant);
                var inlines = ((TextBlock)content.FindName("BodyLead")).Inlines;
                return (
                    string.Concat(inlines.Select(WordsOf)),
                    string.Join(", ", inlines.OfType<System.Windows.Documents.Bold>().Select(WordsOf)),
                    TextOf(content, "GuideText"));
            });

            lead.ShouldBe(expected);
            bold.ShouldBe(strong);
            tuning.Split('\n').Select(line => line[..2]).ShouldBe(["1.", "2.", "3."]);
        });

    private static string WordsOf(System.Windows.Documents.Inline part) => new System.Windows.Documents.TextRange(part.ContentStart, part.ContentEnd).Text;

    // E22d: what only the person can choose in Playnite, each with the way there.
    [Fact]
    public async Task The_conclusion_leads_to_what_makes_Playnite_complete() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToTheEndAsync(assistant, "end");

        (string[] tips, string? problem) = Sta.Run(() =>
        {
            var body = (StackPanel)Open(host, assistant).FindName("Body");
            var pairs = body.Children.OfType<Grid>().SelectMany(pair => pair.Children.OfType<Border>()).ToArray();
            ClickOn(pairs[2]);
            ClickOn(body);
            _environment.LinkFails = true;
            ClickOn(pairs[2]);
            return (pairs.Select(pair => TextsOf(pair)[0]).ToArray(), TextsOf(pairs[2])[1]);
        });

        tips.ShouldBe(["Connect your libraries", "Download covers and pictures", "Solaris theme (optional)", "Recommended extensions"]);
        _environment.Calls.Take(2).ShouldBe(
        [
            "OpenLink playnite://playnite/installaddon/Solaris_b6e50d04-24ae-4ecd-bd3a-080367930992",
            "OpenLink https://github.com/joaovpaes/GameStreamingHelper/wiki/Playnite-guide",
        ]);
        problem.ShouldBe("Playnite did not open. Open it once from the Start menu and try again.");
    });

    // E22d: the first setup of Playnite is up to the person, and the conclusion follows when they come back.
    [Fact]
    public async Task The_conclusion_opens_Playnite_and_follows_what_the_person_did() => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToTheEndAsync(assistant, "end");
        _found = [.. _found, new HealthItem(HealthSubject.Playnite, HealthLevel.Attention, HealthFinding.PlayniteNotSetUp, HealthFix.OpenPlaynite)];
        await assistant.LookAgainAsync(CancellationToken.None);
        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Title.ShouldBe("Almost there"), seen => seen.Left.ShouldBe(["Playnite"]));

        _fixAnswer = HealthAnswer.PlayniteOpened;
        string answer = Sta.Run(() =>
        {
            var left = ((StackPanel)Open(host, assistant).FindName("LeftList")).Children.OfType<Border>().Single();
            string before = TextsOf(left)[1];

            // Clicked from inside the dispatcher, like a real click: what comes after the wait goes back to this thread.
            Dispatcher.CurrentDispatcher.Invoke(() => ClickOn(left));
            var limit = DateTime.UtcNow.AddSeconds(30);
            while (TextsOf(left)[1] == before && DateTime.UtcNow < limit)
            {
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Thread.Sleep(10);
            }

            return TextsOf(left)[1];
        });
        answer.ShouldStartWith("Playnite is open.");
        _fixed.ShouldBe([HealthFix.OpenPlaynite]);

        _found = [.. _found.SkipLast(1)];
        await assistant.LookAgainAsync(CancellationToken.None);
        See(host, assistant).Title.ShouldBe("Everything is ready to stream");
    });

    [Fact]
    public async Task With_nothing_left_it_ends_on_the_dashboard() => await WithAssistantAsync(async (host, assistant) =>
    {
        MakeReady();
        await GoToAsync(assistant, SetupStep.Check);
        await assistant.FinishAsync(CancellationToken.None);

        See(host, assistant).ShouldSatisfyAllConditions(
            seen => seen.Title.ShouldBe("Everything is ready to stream"),
            seen => seen.Left.ShouldBeEmpty(),
            seen => seen.Buttons.ShouldBe(["[Open the dashboard]"]));
        Sta.Run(() =>
        {
            var window = new AssistantWindow(host, _environment, assistant, isFirstTime: true);
            TextOf((FrameworkElement)window.Content, "Subtitle").ShouldStartWith("First time");
            Press((FrameworkElement)window.Content, "GoOnButton");
            return window.LeavesTo;
        }).ShouldBe("Panel");
    });

    // The strings the lines ask for, which only some PCs show.
    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void Every_line_of_Apply_has_its_text(string language) => Sta.Run(() =>
    {
        try
        {
            Sta.UseTexts(longer: false, language);
            string[] tasks =
            [
                .. SetupPlan.EachPiece.SelectMany(piece => new[] { "Install." + piece, "Update." + piece }),
                SetupLine.Sunshine,
                nameof(SetupSettings.SunshineLog),
                nameof(SetupSettings.StartWithWindows),
            ];
            string[] keys =
            [
                .. tasks.Select(task => "Assistant.Task." + task),
                .. new[] { SetupLineStatus.Waiting, SetupLineStatus.Working, SetupLineStatus.Done }.Select(status => "Assistant.Line." + status),
                .. Enum.GetValues<SunshineAnswer>().Select(answer => "SunshineSetup.Answer." + answer),
                "Assistant.Skipped",
                .. Enum.GetValues<SetupTrial>().SelectMany(trial => new[] { "Assistant.Trial." + trial, $"Assistant.Trial.{trial}.Text" }),
                "Assistant.OpenFailed",
            ];
            keys.Where(key => System.Windows.Application.Current.TryFindResource(key) is not string).ShouldBeEmpty();
        }
        finally
        {
            Sta.UseTexts(longer: false);
        }

        return true;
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
    [InlineData(SetupStep.Components, "Dark", 144)]
    [InlineData(SetupStep.Components, "Light", 144)]
    [InlineData(SetupStep.Propose, "Dark")]
    [InlineData(SetupStep.Propose, "Light")]
    [InlineData(SetupStep.Propose, "Dark", 144)]
    [InlineData(SetupStep.Propose, "Light", 144)]
    [InlineData(SetupStep.Apply, "Dark")]
    [InlineData(SetupStep.Apply, "Light")]
    public async Task Each_step_matches_its_reference_picture(SetupStep step, string theme, int dpi = 96) => await WithAssistantAsync(async (host, assistant) =>
    {
        _downloads.Wrong.Add(ComponentId.Rtss); // so the last step has a line of each kind
        await GoToAsync(assistant, step);

        string? problem = Sta.Run(() =>
        {
            var picture = PageLayout.Picture(Open(host, assistant, theme, step == SetupStep.Propose ? _tallestWindow : _tallWindow), dpi);
            return ReferencePictures.Compare($"assistant-{step.ToString().ToLowerInvariant()}-{theme.ToLowerInvariant()}-{dpi * 100 / 96}", picture);
        });

        (problem ?? string.Empty).ShouldBeEmpty();
    });

    [Theory]
    [InlineData("check", "Dark")]
    [InlineData("check", "Light")]
    [InlineData("end", "Dark")]
    [InlineData("end", "Light")]
    [InlineData("end", "Dark", 144)]
    [InlineData("end", "Light", 144)]
    [InlineData("end-left", "Dark")]
    [InlineData("end-left", "Light")]
    public async Task The_end_matches_its_reference_picture(string what, string theme, int dpi = 96) => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToTheEndAsync(assistant, what);

        string? problem = Sta.Run(() =>
        {
            var picture = PageLayout.Picture(Open(host, assistant, theme, _window), dpi);
            return ReferencePictures.Compare($"assistant-{what}-{theme.ToLowerInvariant()}-{dpi * 100 / 96}", picture);
        });

        (problem ?? string.Empty).ShouldBeEmpty();
    });

    // E20: while the PC is read.
    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public async Task While_it_looks_it_matches_its_reference_picture(string theme) => await WithAssistantAsync((host, assistant) =>
    {
        string? problem = Sta.Run(() =>
            ReferencePictures.Compare($"assistant-looking-{theme.ToLowerInvariant()}-100", PageLayout.Picture(Open(host, assistant, theme, _window))));

        (problem ?? string.Empty).ShouldBeEmpty();
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData("check")]
    [InlineData("check-asking")]
    [InlineData("end-left")]
    public async Task The_end_follows_the_visual_rules(string what) => await WithAssistantAsync(async (host, assistant) =>
    {
        await GoToTheEndAsync(assistant, what);
        Broken(host, assistant).ShouldBeEmpty();
    });

    // ADR 0048, L2: the rules every other screen goes by, also with texts 40% longer.
    [Theory]
    [InlineData(SetupStep.Detect)]
    [InlineData(SetupStep.Components)]
    [InlineData(SetupStep.Propose)]
    [InlineData(SetupStep.Apply)]
    public async Task Each_step_follows_the_visual_rules(SetupStep step) => await WithAssistantAsync(async (host, assistant) =>
    {
        _downloads.Wrong.Add(ComponentId.Sunshine);
        await GoToAsync(assistant, step);
        Broken(host, assistant).ShouldBeEmpty();
    });

    private string[] Broken(AppHost host, SetupAssistant assistant) => Sta.Run(() =>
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

    private async Task GoToTheEndAsync(SetupAssistant assistant, string what)
    {
        if (what == "end")
        {
            MakeReady();
        }

        await GoToAsync(assistant, SetupStep.Check);
        if (what == "check-asking")
        {
            var trial = assistant.TryScreenAsync(CancellationToken.None);
            await assistant.StopTrialAsync();
            await trial;
        }
        else if (what != "check")
        {
            _found = what == "end" ? _found : _almostReady;
            await assistant.FinishAsync(CancellationToken.None);
        }
    }

    private void MakeReady()
    {
        foreach (var component in ApprovedComponents.All)
        {
            _installed[component.Id] = new InstalledComponent(component.Version);
        }

        _sunshine.IsInstalled = true;
        _sunshine.HasViGEmBus = true;
        _startup.Enable(@"C:\App\GameStreamingHelper.exe");
        _found = [new(HealthSubject.Extension, HealthLevel.Ok, HealthFinding.ExtensionReady)];
    }

    private static async Task GoToAsync(SetupAssistant assistant, SetupStep step)
    {
        await assistant.LookAsync(CancellationToken.None);
        while (assistant.State.Step < step)
        {
            if (assistant.State.CanApply)
            {
                await assistant.ApplyAsync(CancellationToken.None);
            }
            else
            {
                assistant.GoOn();
            }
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

    private FrameworkElement Open(AppHost host, SetupAssistant assistant, string theme = "Dark", Size? size = null)
    {
        Sta.UseTheme(theme);
        var content = (FrameworkElement)new AssistantWindow(host, _environment, assistant).Content;
        content.Measure(size ?? _tallWindow);
        content.Arrange(new Rect(size ?? _tallWindow));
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
            TextOf(content, "BodyTitle"),
            TextOf(content, "BodyLead"),
            TextOf(content, "FootText"),
            ((StackPanel)content.FindName("Body")).Children.OfType<Border>().Count(),
            buttons,
            ((UIElement)content.FindName("AdministratorCallout")).Visibility == Visibility.Visible,
            ((UIElement)content.FindName("Track")).Visibility == Visibility.Visible,
            Trial(content),
            [.. ((StackPanel)content.FindName("LeftList")).Children.OfType<Border>().Select(row => TextsOf(row)[0])],
            assistant.State.Lines is null || assistant.State.Step != SetupStep.Apply ? [] : [.. ((StackPanel)content.FindName("Body")).Children.OfType<Border>().Select(LineOf)],
            ((UIElement)content.FindName("LookingRing")).Visibility == Visibility.Visible);
    });

    /// <summary>The notice of ADR 0052, as the step shows it; where it is shown, its button is pressed too.</summary>
    private (bool IsShown, string Title, string Text, bool CanGoOn) Guide(AppHost host, SetupAssistant assistant, string language) => Sta.Run(() =>
    {
        try
        {
            Sta.UseTexts(longer: false, language);
            var content = Open(host, assistant);
            bool isShown = ((UIElement)content.FindName("GuideCallout")).Visibility == Visibility.Visible;
            var seen = (isShown, TextOf(content, "GuideTitle"), TextOf(content, "GuideText"), ((Button)content.FindName("GoOnButton")).IsEnabled);
            if (isShown)
            {
                Press(content, "GuideButton");
            }

            return seen;
        }
        finally
        {
            Sta.UseTexts(longer: false);
        }
    });

    private static string? Trial(FrameworkElement content) => ((UIElement)content.FindName("TrialCard")).Visibility != Visibility.Visible
        ? null
        : string.Join(" | ", ((StackPanel)content.FindName("TrialButtons")).Children.OfType<Button>()
            .Where(button => button.Visibility == Visibility.Visible)
            .Select(button => $"[{button.Content}]")
            .Prepend(TextOf(content, "TrialText"))
            .Prepend(TextOf(content, "TrialTitle")));

    private static string[] TextsOf(Border row) =>
        [.. ((DockPanel)row.Child).Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().Select(text => text.Text)];

    private static string LineOf(Border row)
    {
        var parts = (DockPanel)row.Child;
        var texts = parts.Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().Select(text => text.Text);
        var undo = parts.Children.OfType<Button>().Single();
        return string.Join(" | ", undo.Visibility == Visibility.Visible ? texts.Append($"[{undo.Content}]") : texts);
    }

    private static IEnumerable<Button> Buttons(FrameworkElement content) =>
        ((StackPanel)content.FindName("Body")).Children.OfType<Border>().SelectMany(row => ((DockPanel)row.Child).Children.OfType<Button>());

    private static IEnumerable<string> TextsUnder(DependencyObject root) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(root)).Select(i => VisualTreeHelper.GetChild(root, i))
            .SelectMany(child => child is TextBlock text ? [text.Text] : TextsUnder(child));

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

    private Task<HealthAnswer> FixAsync(HealthItem item)
    {
        _fixed.Add(item.Fix);
        return Task.FromResult(_fixAnswer);
    }

    /// <summary>The one button of a row, or the one that is by itself in the body.</summary>
    private static void ClickOn(FrameworkElement place) =>
        (place is Border { Child: DockPanel row } ? row.Children : ((StackPanel)place).Children).OfType<Button>().Single()
            .RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private void PressIn(AppHost host, SetupAssistant assistant, string button) => Sta.Run(() =>
    {
        Press(Open(host, assistant), button);
        return true;
    });

    private static void Press(FrameworkElement content, string button) => ((Button)content.FindName(button)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private async Task WithAssistantAsync(Func<AppHost, SetupAssistant, Task> check, bool withCovers = false, bool rescueOn = true)
    {
        var settings = AppSettings.CreateDefault();
        var host = await AppHost.StartOfflineAsync(settings with { Features = settings.Features.With(FeatureCatalog.RescueKey, rescueOn) }, _folder);
        try
        {
            var forThePc = new FakeInstaller(_installed);
            host.UseComponents(_installed, _downloads, new FakeInstaller(_installed), forThePc, new FakePcSetup(forThePc, _sunshine), () => _streamOn);
            host.Assistant.ShouldBeNull();
            host.UseSunshine(_sunshine, Programs, () => true, () => _streamOn, withCovers ? new SunshineCoverFiles(_folder) : null);
            using var health = new HealthService(
                _ => Task.FromResult(_found), (item, _) => FixAsync(item), () => _streamOn, TimeProvider.System, new NullDiagnosticLog());
            host.UseHealth(health);
            host.UseAssistant(
                (item, _) => FixAsync(item),
                _startup,
                () => _screen,
                () => [],
                () => _streamOn);
            await check(host, host.Assistant.ShouldNotBeNull());
        }
        finally
        {
            await host.DisposeAsync();
        }
    }

    private sealed record Seen(
        string Chip, string Title, string Lead, string Foot, int Rows, string[] Buttons, bool AsksForAdministrator, bool HasBar, string? Trial, string[] Left, string[] Lines, bool IsLooking);
}
