using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Sunshine;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ListBox = System.Windows.Controls.ListBox;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E52c (ADR 0027): the "Sunshine settings" card of the General screen, over a Sunshine made of two texts.</summary>
[Collection(Sta.Collection)]
public sealed class SunshineCardTests : IDisposable
{
    private const string ScreenOn = FakeSunshine.RestIsReady + "dd_configuration_option = ensure_active\n";

    // A folder with the same name on every PC: it is in the pictures.
    private const string Programs = @"C:\Users\Ana\AppData\Local\GameStreamingHelper\bin";
    private const string OnlyDesktop = """{"apps":[{"name":"Desktop"}]}""";
    private const string WithPlaynite = """{"apps":[{"name":"Playnite","cmd":"C:\\Users\\Ana\\AppData\\Local\\GameStreamingHelper\\bin\\GameStreamingHelper.LaunchWait.exe --playnite"}]}""";
    private const string WithTheTrigger = """{"apps":[{"name":"Playnite","cmd":"C:\\Users\\Ana\\AppData\\Local\\GameStreamingHelper\\bin\\GameStreamingHelper.LaunchWait.exe --playnite","prep-cmd":[{"do":"C:\\Users\\Ana\\AppData\\Local\\GameStreamingHelper\\bin\\GameStreamingHelper.Trigger.exe start","undo":""}]}]}""";
    private const string FromAnOldFolder = """{"apps":[{"name":"Playnite","cmd":"\"D:\\Apps\\SunshineHelper.LaunchWait.exe\" C:\\Playnite\\Playnite.FullscreenApp.exe","prep-cmd":[{"do":"\"D:\\Apps\\SunshineHelper.Trigger.exe\" start","undo":"\"D:\\Apps\\SunshineHelper.Trigger.exe\" end","elevated":true}]}]}""";

    private static readonly Size _tallWindow = new(1240, 2600);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "shtests", Guid.NewGuid().ToString("N"));
    private readonly FakeSunshine _sunshine = new(Programs) { Files = new SunshineFiles(ScreenOn, WithPlaynite) };
    private readonly FakeMainWindowEnvironment _environment = new();
    private bool _programsThere = true;

    public SunshineCardTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task With_the_switch_off_there_is_no_card_and_nobody_reads_Sunshine() => await WithHostAsync(switchOn: false, async host =>
    {
        Card(host).Shown.ShouldBeFalse();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        host.Sunshine!.State.ShouldBeNull();
    });

    [Fact]
    public async Task Shows_before_and_after_applies_and_takes_it_back() => await WithHostAsync(switchOn: true, async host =>
    {
        await LookAsync(host);
        var card = Card(host);
        card.Parts.ShouldBe(["Leave the screen to this app", "Tell this app when the stream begins and ends"]);
        card.Lines[0].ShouldBe(["Screen changes by Sunshine", "ensure_active", "disabled"]);
        card.Lines[1].ShouldBe(["Playnite: commands at the start and at the end", "(none)", $"\"{Programs}\\GameStreamingHelper.Trigger.exe\" start\r\n\"{Programs}\\GameStreamingHelper.Trigger.exe\" end"]);
        card.Apply.ShouldBe("Apply 2 changes");
        card.Undo.ShouldBeFalse();
        card.Ready.ShouldBeFalse();

        Click(host, "ApplySunshineButton");
        await Eventually(() => host.Sunshine!.State!.Answer == SunshineAnswer.Applied && !host.Sunshine.IsBusy);
        await LookedByTheCardAsync(host);

        card = Card(host);
        card.Apply.ShouldBeNull();
        card.Lines.ShouldBeEmpty();
        card.Ready.ShouldBeTrue();
        card.Undo.ShouldBeTrue();

        Click(host, "UndoSunshineButton");
        await Eventually(() => host.Sunshine!.State!.Answer == SunshineAnswer.Undone && !host.Sunshine.IsBusy);

        _sunshine.Files!.Conf.ShouldBe(ScreenOn);
        _sunshine.Asked.ShouldBe(["apply Screen, Commands", "undo"]);
    });

    [Fact]
    public async Task A_command_that_runs_for_every_application_says_so() => await WithHostAsync(switchOn: true, async host =>
    {
        _sunshine.Files = new SunshineFiles(
            FakeSunshine.RestIsReady + """global_prep_cmd = [{"do":"\"D:\\Apps\\GameStreamingHelper.Trigger.exe\" start","undo":"\"D:\\Apps\\GameStreamingHelper.Trigger.exe\" end"}]""" + "\ndd_configuration_option = disabled\n",
            WithPlaynite);

        await LookAsync(host);

        Card(host).Lines.ShouldHaveSingleItem()[0].ShouldBe("All applications: commands at the start and at the end");
    });

    [Fact]
    public async Task Without_an_application_for_Playnite_the_app_makes_one() => await WithHostAsync(switchOn: true, async host =>
    {
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, OnlyDesktop);
        await LookAsync(host);

        var card = Card(host);
        card.Parts.ShouldBe(["Open Playnite from Moonlight"]);
        card.Lines.ShouldBe(
        [
            ["Playnite: new application", "(none)", $"\"{Programs}\\GameStreamingHelper.LaunchWait.exe\" --playnite"],
            ["Playnite: commands at the start and at the end", "(none)", $"\"{Programs}\\GameStreamingHelper.Trigger.exe\" start\r\n\"{Programs}\\GameStreamingHelper.Trigger.exe\" end"],
        ]);
        card.Apply.ShouldBe("Apply 2 changes");

        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, """{"apps":[{"name":"TV","cmd":"C:\\Playnite\\Playnite.FullscreenApp.exe","prep-cmd":[{"do":"C:\\Users\\Ana\\AppData\\Local\\GameStreamingHelper\\bin\\GameStreamingHelper.Trigger.exe start","undo":""}]}]}""");
        host.Sunshine!.Look();

        Card(host).Lines.ShouldHaveSingleItem().ShouldBe(
            ["TV: command that opens the application", @"C:\Playnite\Playnite.FullscreenApp.exe", $"\"{Programs}\\GameStreamingHelper.LaunchWait.exe\" \"C:\\Playnite\\Playnite.FullscreenApp.exe\""]);
    });

    // E13e: with the switch of the rescue mode on, and never as something that is lacking.
    [Fact]
    public async Task The_rescue_mode_is_offered_with_its_switch_on() => await WithHostAsync(switchOn: true, rescueOn: true, check: async host =>
    {
        await LookAsync(host);
        await host.Sunshine!.ApplyAsync(SunshineParts.All & ~SunshineParts.Rescue, CancellationToken.None);

        var card = Card(host);
        card.Parts.ShouldBe(["Put the rescue mode in Moonlight"]);
        card.Lines.ShouldBe(
        [
            ["Resgate (Rescue): new application", "(none)", $"\"{Programs}\\GameStreamingHelper.LaunchWait.exe\" --rescue"],
            ["Resgate (Rescue): commands at the start and at the end", "(none)", $"\"{Programs}\\GameStreamingHelper.Trigger.exe\" end"],
        ]);
        host.Sunshine!.State!.Standing.ShouldBe(SunshineStanding.Suggestion);
    });

    [Fact]
    public async Task An_AMD_card_gets_a_recommendation_of_its_own() => await WithHostAsync(switchOn: true, async host =>
    {
        _sunshine.UsesAmd = true;
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, """{"apps":[{"name":"P","prep-cmd":[{"do":"GameStreamingHelper.Trigger.exe start","undo":""}]}]}""");
        await LookAsync(host);
        await host.Sunshine!.ApplyAsync(SunshineParts.Commands, CancellationToken.None);

        var card = Card(host);
        card.Parts.ShouldBe(["Use the video settings recommended for your AMD card"]);
        card.Lines.ShouldBe([["Largest size of each frame, in bits", "(Sunshine default)", "6400000"], ["AV1 video format", "(Sunshine default)", "1 (off)"]]);
        card.Apply.ShouldBe("Apply 2 changes");
        card.Ready.ShouldBeFalse();
    });

    [Fact]
    public async Task The_controller_and_the_log_have_a_choice_of_their_own() => await WithHostAsync(switchOn: true, async host =>
    {
        _sunshine.Files = new SunshineFiles("min_log_level = 2\n", WithTheTrigger);
        await LookAsync(host);
        await host.Sunshine!.ApplyAsync(SunshineParts.Commands, CancellationToken.None);

        var card = Card(host);
        card.Parts.ShouldBe(["Create the controller the overlay understands", "Write in Sunshine's log what this app needs to read"]);
        card.Lines.ShouldBe(
        [
            ["Controller Sunshine creates", "(Sunshine default)", "x360 (Xbox 360)"],
            ["Program that creates the controller", "(Sunshine default)", "vigembus"],
            ["Detail of the log", "2 (normal)", "1 (detailed)"],
        ]);
        card.Apply.ShouldBe("Apply 3 changes");
    });

    [Fact]
    public async Task Only_what_is_chosen_is_applied() => await WithHostAsync(switchOn: true, async host =>
    {
        await LookAsync(host);
        Sta.Run(() =>
        {
            var content = Open(host);
            var choices = Choices(content);
            var apply = (Button)content.FindName("ApplySunshineButton");
            choices[1].IsChecked = false;
            apply.Content.ShouldBe("Apply 1 change");
            choices[0].IsChecked = false;
            apply.Content.ShouldBe("Apply");
            apply.IsEnabled.ShouldBeFalse();
            choices[0].IsChecked = true;
            apply.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            return true;
        });

        await Eventually(() => _sunshine.Asked.Count == 1);

        _sunshine.Asked.ShouldBe(["apply Screen"]);
    });

    [Fact]
    public async Task While_Sunshine_changes_the_card_waits_and_says_what_to_do() => await WithHostAsync(switchOn: true, async host =>
    {
        await LookAsync(host);
        FootOf(host).ShouldBe(("You choose what to apply.", true, true));
        _sunshine.Hold = new TaskCompletionSource();

        Click(host, "ApplySunshineButton");
        await Eventually(() => _sunshine.Asked.Count == 1);
        (string text, bool canApply, bool canChoose) = FootOf(host);
        text.ShouldStartWith("Setting up Sunshine. If Windows asks for permission");
        canApply.ShouldBeFalse();
        canChoose.ShouldBeFalse();

        _sunshine.Hold.SetResult();
        await Eventually(() => !host.Sunshine!.IsBusy);
        host.Sunshine!.State!.Answer.ShouldBe(SunshineAnswer.Applied);
    });

    [Fact]
    public async Task A_change_is_read_aloud_as_before_and_after() => await WithHostAsync(switchOn: true, async host =>
    {
        await LookAsync(host);

        string[] names = Sta.Run(() => Lines(Open(host))[0].Children.OfType<TextBlock>().Select(AutomationProperties.GetName).ToArray());

        names[1].ShouldBe("Before: ensure_active");
        names[2].ShouldBe("After: disabled");
    });

    // E13h: the covers, over real files.
    [Fact]
    public async Task A_cover_is_chosen_applied_and_taken_back() => await WithHostAsync(switchOn: true, async host =>
    {
        string mine = MyPicture("mine.png");
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady + "dd_configuration_option = disabled\n", WithPicture(mine));
        host.UseSunshine(_sunshine, Programs, () => true, () => false, Covers());
        await LookAsync(host);
        Sta.Run(() =>
        {
            var content = Open(host);
            var list = Lists(content).ShouldHaveSingleItem();
            list.Items.Cast<ListBoxItem>().Select(AutomationProperties.GetName).ShouldBe(["Brand", "Green", "App screen", "My picture"]);
            list.SelectedIndex.ShouldBe(3, "the picture of the person stays");
            IsShown(content, "ApplySunshineButton").ShouldBeFalse();

            list.SelectedIndex = 1;
            var apply = (Button)content.FindName("ApplySunshineButton");
            IsShown(content, "ApplySunshineButton").ShouldBeTrue();
            apply.Content.ShouldBe("Apply 1 change");
            list.SelectedIndex = 3;
            IsShown(content, "ApplySunshineButton").ShouldBeFalse();
            list.SelectedIndex = 1;
            apply.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            return true;
        });
        await Eventually(() => host.Sunshine!.State!.Answer == SunshineAnswer.Applied && !host.Sunshine.IsBusy);

        _sunshine.Asked.ShouldBe(["apply PlayniteGreen"]);
        _sunshine.Files!.Apps!.ShouldContain("playnitegreen.png");
        File.ReadAllBytes(host.Sunshine!.PathOf(SunshineParts.PlayniteOwn).Replace(Programs, _folder, StringComparison.Ordinal)).ShouldBe(File.ReadAllBytes(mine));

        Click(host, "UndoSunshineButton");
        await Eventually(() => host.Sunshine!.State!.Answer == SunshineAnswer.Undone && !host.Sunshine.IsBusy);
        _sunshine.Files!.Apps.ShouldBe(WithPicture(mine));
    });

    [Fact]
    public async Task A_picture_of_the_person_becomes_a_cover() => await WithHostAsync(switchOn: true, async host =>
    {
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady + "dd_configuration_option = disabled\n", WithTheTrigger);
        host.UseSunshine(_sunshine, Programs, () => true, () => false, Covers());
        await LookAsync(host);
        string mine = MyPicture("mine.png");
        string text = Path.Combine(_folder, "text.png");
        await File.WriteAllTextAsync(text, "no picture", TestContext.Current.CancellationToken);

        Sta.Run(() =>
        {
            var content = Open(host);
            Lists(content).ShouldHaveSingleItem().SelectedItem.ShouldBeNull("it shows the picture of Sunshine");
            var picker = (CoverPicker)((ContentControl)content.FindName("SunshineCoversPlace")).Content;
            var problem = new TextBlock();
            Wait(() => picker.TakeAsync(text, problem));
            problem.Visibility.ShouldBe(Visibility.Visible);

            Wait(() => picker.TakeAsync(mine, problem));
            problem.Visibility.ShouldBe(Visibility.Collapsed);
            var list = Descendants<ListBox>(picker).ShouldHaveSingleItem();
            list.Items.Count.ShouldBe(4);
            ((ListBoxItem)list.SelectedItem).Tag.ShouldBe(SunshineParts.PlayniteOwn);
            ((Button)content.FindName("ApplySunshineButton")).Content.ShouldBe("Apply 1 change");
            return true;
        });
        byte[] written = await File.ReadAllBytesAsync(Path.Combine(_folder, "covers", "playniteown.png"), TestContext.Current.CancellationToken);
        written.AsSpan(16, 8).ToArray().ShouldBe([0, 0, 2, 88, 0, 0, 3, 32], "600 x 800");
    });

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void Every_state_and_answer_has_its_text(string language)
    {
        string[] keys =
        [
            .. Enum.GetNames<SunshineStanding>().Select(name => "Standing." + name),
            .. Enum.GetNames<SunshineNote>().Where(name => name != "None").Select(name => "Note." + name),
            .. Enum.GetNames<SunshineAnswer>().Select(name => "Answer." + name),
            .. Enum.GetNames<SunshineChangeKind>().Where(name => name is not (nameof(SunshineChangeKind.Option) or nameof(SunshineChangeKind.Cover))).Select(name => "Change." + name),
            .. new[] { SunshineSetup.ScreenOption, SunshineSetup.FrameSizeOption, SunshineSetup.Av1Option, SunshineSetup.GamepadOption, SunshineSetup.GamepadDriverOption, SunshineSetup.LogLevelOption }.Select(name => "Option." + name),
            .. SunshineSetupContract.EachPart.SelectMany(part => new[] { "Part." + part, $"Part.{part}.Hint" }),
        ];

        var missing = Sta.Run(() =>
        {
            Sta.UseTexts(longer: false, language);
            try
            {
                return keys.Where(key => System.Windows.Application.Current.TryFindResource("SunshineSetup." + key) is not string).ToArray();
            }
            finally
            {
                Sta.UseTexts(longer: false);
            }
        });

        missing.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("first", "Dark")]
    [InlineData("first", "Light")]
    [InlineData("new-app", "Dark")]
    [InlineData("new-app", "Light")]
    [InlineData("no-playnite", "Dark")]
    [InlineData("no-playnite", "Light")]
    [InlineData("moved", "Dark")]
    [InlineData("moved", "Light")]
    [InlineData("controller", "Dark")]
    [InlineData("controller", "Light")]
    [InlineData("no-driver", "Dark")]
    [InlineData("no-driver", "Light")]
    [InlineData("amd", "Dark")]
    [InlineData("amd", "Light")]
    [InlineData("rescue", "Dark")]
    [InlineData("rescue", "Light")]
    [InlineData("ready", "Dark")]
    [InlineData("ready", "Light")]
    [InlineData("waiting", "Dark")]
    [InlineData("waiting", "Light")]
    public async Task The_Sunshine_card_matches_its_reference_picture(string state, string theme) => await WithHostAsync(switchOn: true, rescueOn: state == "rescue", check: async host =>
    {
        if (state == "moved")
        {
            _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady + "dd_configuration_option = disabled\n", FromAnOldFolder);
        }

        else if (state is "new-app" or "no-playnite")
        {
            _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady, OnlyDesktop);
        }

        else if (state is "controller" or "no-driver")
        {
            _sunshine.Files = new SunshineFiles("dd_configuration_option = disabled\nmin_log_level = 2\n", WithTheTrigger);
        }

        _sunshine.HasViGEmBus = state != "no-driver";
        _sunshine.HasPlaynite = state != "no-playnite";
        _sunshine.UsesAmd = state == "amd";
        _programsThere = state != "waiting";
        await LookAsync(host);
        if (state == "ready")
        {
            await host.Sunshine!.ApplyAsync(SunshineParts.All, CancellationToken.None);
        }
        else if (state == "amd")
        {
            await host.Sunshine!.ApplyAsync(SunshineParts.Screen | SunshineParts.Commands, CancellationToken.None);
        }

        else if (state == "rescue")
        {
            await host.Sunshine!.ApplyAsync(SunshineParts.All & ~SunshineParts.Rescue, CancellationToken.None);
        }

        string? problem = Sta.Run(() => ReferencePictures.Compare($"general-sunshine-{state}-{theme.ToLowerInvariant()}-100", Draw(host, theme)));

        (problem ?? string.Empty).ShouldBeEmpty();
    });

    [Theory]
    [InlineData("covers", "Dark")]
    [InlineData("covers", "Light")]
    [InlineData("covers-chosen", "Dark")]
    [InlineData("covers-chosen", "Light")]
    public async Task The_covers_match_their_reference_picture(string state, string theme) => await WithHostAsync(switchOn: true, rescueOn: true, check: async host =>
    {
        _sunshine.Files = new SunshineFiles(FakeSunshine.RestIsReady + "dd_configuration_option = disabled\n", WithPicture(MyPicture("mine.png")));
        host.UseSunshine(_sunshine, Programs, () => true, () => false, Covers());
        await LookAsync(host);

        string? problem = Sta.Run(() => ReferencePictures.Compare($"general-sunshine-{state}-{theme.ToLowerInvariant()}-100", Draw(host, theme, content =>
        {
            if (state == "covers-chosen")
            {
                var lists = Lists(content);
                lists[0].SelectedIndex = 2;
                lists[1].SelectedIndex = 1;
            }
        })));

        (problem ?? string.Empty).ShouldBeEmpty();
    });

    /// <summary>Lets the thread of the window work until this ends.</summary>
    private static void Wait(Func<Task> work)
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
        var frame = new DispatcherFrame();
        var task = work();
        task.GetAwaiter().OnCompleted(() => frame.Continue = false);
        Dispatcher.PushFrame(frame);
        task.GetAwaiter().GetResult();
    }

    private SunshineCoverFiles Covers() => new(_folder, path => CurtainCoverStore.DrawForMoonlight(path, new ListDiagnosticLog()));

    /// <summary>One of the covers stands for a picture of the person.</summary>
    private string MyPicture(string name)
    {
        string path = Path.Combine(_folder, name);
        using var picture = SunshineCoverFiles.Open(SunshineParts.RescueScreen);
        using var file = File.Create(path);
        picture.CopyTo(file);
        return path;
    }

    private static string WithPicture(string path) =>
        WithTheTrigger.Replace("\"name\"", $"\"image-path\":\"{path.Replace(@"\", @"\\", StringComparison.Ordinal)}\",\"name\"", StringComparison.Ordinal);

    private static List<ListBox> Lists(FrameworkElement content) => Descendants<ListBox>((CoverPicker)((ContentControl)content.FindName("SunshineCoversPlace")).Content);

    private static List<T> Descendants<T>(DependencyObject parent) where T : DependencyObject =>
        [.. LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().SelectMany(child => child is T found ? [found] : Descendants<T>(child))];

    private CroppedBitmap Draw(AppHost host, string theme, Action<FrameworkElement>? before = null)
    {
        var content = Open(host, theme);
        before?.Invoke(content);
        content.Measure(_tallWindow);
        content.Arrange(new Rect(_tallWindow));
        content.UpdateLayout();
        var page = new RenderTargetBitmap((int)_tallWindow.Width, (int)_tallWindow.Height, 96, 96, PixelFormats.Pbgra32);
        page.Render(content);
        var card = (FrameworkElement)content.FindName("SunshinePanel");
        Point corner = card.TranslatePoint(default, content);
        var picture = new CroppedBitmap(page, new Int32Rect((int)corner.X, (int)corner.Y, (int)Math.Ceiling(card.ActualWidth), (int)Math.Ceiling(card.ActualHeight)));
        picture.Freeze();
        return picture;
    }

    private FrameworkElement Open(AppHost host, string theme = "Dark") => PageLayout.Open(host, _environment, "General", theme);

    /// <summary>The look of the page itself runs in the background; this one is waited for.</summary>
    private static async Task LookAsync(AppHost host)
    {
        await LookedByTheCardAsync(host);
        host.Sunshine!.Look();
    }

    private static Task LookedByTheCardAsync(AppHost host) => Eventually(() => !host.Sunshine!.IsBusy);

    private void Click(AppHost host, string button) => Sta.Run(() =>
    {
        ((Button)Open(host).FindName(button)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        return true;
    });

    private (string Text, bool CanApply, bool CanChoose) FootOf(AppHost host) => Sta.Run(() =>
    {
        var content = Open(host);
        return (
            ((TextBlock)content.FindName("SunshineAnswerText")).Text,
            ((Button)content.FindName("ApplySunshineButton")).IsEnabled,
            ((UIElement)content.FindName("SunshineChanges")).IsEnabled);
    });

    private static List<StackPanel> Rows(FrameworkElement content) =>
        [.. ((StackPanel)content.FindName("SunshineChanges")).Children.OfType<Border>().Select(row => (StackPanel)row.Child)];

    private static List<CheckBox> Choices(FrameworkElement content) => [.. Rows(content).Select(row => row.Children.OfType<CheckBox>().Single())];

    private static List<Grid> Lines(FrameworkElement content) => [.. Rows(content).SelectMany(row => row.Children.OfType<Grid>())];

    private Seen Card(AppHost host) => Sta.Run(() =>
    {
        var content = Open(host);
        var apply = (Button)content.FindName("ApplySunshineButton");
        return new Seen(
            IsShown(content, "SunshinePanel"),
            IsShown(content, "SunshineReadyChip"),
            IsShown(content, "UndoSunshineButton"),
            IsShown(content, "ApplySunshineButton") ? (string)apply.Content : null,
            [.. Choices(content).Select(choice => (string)choice.Content)],
            [.. Lines(content).Select(line => line.Children.OfType<TextBlock>().Select(text => text.Text).ToArray())]);
    });

    private static bool IsShown(FrameworkElement content, string name) => ((UIElement)content.FindName(name)).Visibility == Visibility.Visible;

    private async Task WithHostAsync(bool switchOn, Func<AppHost, Task> check, bool rescueOn = false)
    {
        var settings = AppSettings.CreateDefault();
        var features = settings.Features.With(FeatureCatalog.SetupAssistantKey, false).With(FeatureCatalog.SunshineSetupKey, switchOn).With(FeatureCatalog.RescueKey, rescueOn);
        var host = await AppHost.StartOfflineAsync(settings with { Features = features }, _folder);
        try
        {
            host.UseSunshine(_sunshine, Programs, () => _programsThere, () => false);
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

    private sealed record Seen(bool Shown, bool Ready, bool Undo, string? Apply, IReadOnlyList<string> Parts, IReadOnlyList<string[]> Lines);
}
