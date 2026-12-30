using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.DesktopWindows;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Domain.Session;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>The screen of the rescue mode (E13, docs/adr/0027): its pictures, its texts and what it does with a press.</summary>
[Collection(Sta.Collection)]
public sealed class RescueWindowTests
{
    private static readonly Size _screen = new(1920, 1080);

    public static TheoryData<string, string> Scenes()
    {
        var data = new TheoryData<string, string>();
        foreach (string scene in new[] { "Working", "Back", "InPart", "NotBack", "NoStream", "Programs", "Question" })
        {
            data.Add(scene, "Dark");
            data.Add(scene, "Light");
        }

        return data;
    }

    // E20: also at 150%, where the thin lines and the texts are drawn with other pixels.
    [Theory]
    [InlineData("Programs", "Dark")]
    [InlineData("Programs", "Light")]
    [InlineData("Question", "Dark")]
    [InlineData("Question", "Light")]
    public void At_150_percent_it_matches_its_reference_picture(string scene, string theme)
    {
        string? problem = Sta.Run(() => ReferencePictures.Compare($"rescue-{scene.ToLowerInvariant()}-{theme.ToLowerInvariant()}-150", Draw(scene, theme, 144)));

        (problem ?? string.Empty).ShouldBeEmpty();
    }

    /// <summary>Everything a line can say, by what each part of the work answers.</summary>
    public static TheoryData<RescueTask, string> Notes()
    {
        var data = new TheoryData<RescueTask, string>();
        Add(RescueTask.TakeOver, Enum.GetNames<AppTakeoverResult>());
        Add(RescueTask.Frozen, Enum.GetNames<ResumeResult>());
        Add(RescueTask.Pc, Enum.GetNames<RestoreStatus>());
        Add(RescueTask.Rtss, Enum.GetNames<RescueRtss>());
        Add(RescueTask.App, ["Open", "DidNotOpen"]);
        return data;

        void Add(RescueTask task, string[] notes)
        {
            foreach (string note in notes.Concat(["Timeout", "Error"]))
            {
                data.Add(task, note);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Scenes))]
    public void Every_scene_matches_its_reference_picture(string scene, string theme)
    {
        string? problem = Sta.Run(() => ReferencePictures.Compare($"rescue-{scene.ToLowerInvariant()}-{theme.ToLowerInvariant()}-100", Draw(scene, theme)));

        (problem ?? string.Empty).ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Notes))]
    public void Every_answer_has_words_in_both_languages(RescueTask task, string note)
    {
        foreach (string language in new[] { "pt-BR", "en" })
        {
            var texts = Sta.Run(() =>
            {
                Sta.UseTexts(longer: false, language);
                var screen = Over(isStreamWaiting: true);
                screen.Show(new RescueLine(task, RescueStatus.Failed, note));
                return TextsOf(new RescueWindow(screen));
            });

            texts.ShouldNotContain(text => text.StartsWith("Rescue.", StringComparison.Ordinal), $"{language}: a text is missing");
        }
    }

    /// <summary>What the last choice did, and why each program is there.</summary>
    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    public void Every_news_and_every_reason_has_words(string language)
    {
        var texts = Sta.Run(() =>
        {
            Sta.UseTexts(longer: false, language);
            List<string> all = [];
            foreach (var kind in Enum.GetValues<RescueNewsKind>())
            {
                var screen = Over(isStreamWaiting: true);
                screen.Show(new RescueNews(kind, "Charlie"));
                all.AddRange(TextsOf(new RescueWindow(screen)));
            }

            var choosing = Over(isStreamWaiting: true);
            choosing.Show([.. Enum.GetValues<StuckReason>().Select((reason, i) => Program(i + 1, "Charlie", reason))]);
            all.AddRange(TextsOf(new RescueWindow(choosing)));
            choosing.Choose(new RescueChoice(RescueAction.ClosePrograms));
            all.AddRange(TextsOf(new RescueWindow(choosing)));
            choosing.Choose(choosing.Choices[0]);
            all.AddRange(TextsOf(new RescueWindow(choosing)));
            return all;
        });

        texts.ShouldNotContain(text => text.StartsWith("Rescue.", StringComparison.Ordinal), $"{language}: a text is missing");
        texts.ShouldNotContain(text => text.Contains("{0}", StringComparison.Ordinal));
    }

    /// <summary>The worst case: every line with its longest text, in a language 40% longer, on the shape of screen with the least room.</summary>
    [Theory]
    [InlineData("InPart", 1920, 1080)]
    [InlineData("NotBack", 1920, 1080)]
    [InlineData("Back", 1024, 768)]
    [InlineData("Programs", 1920, 1080)]
    [InlineData("Question", 1920, 1080)]
    public void Nothing_is_cut_with_longer_texts(string scene, double width, double height)
    {
        var (cut, small, overlap, overlapRight) = Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            Sta.UseTexts(longer: true, "pt-BR");
            var window = new RescueWindow(SceneOf(scene));
            Arrange(window, new Size(width, height));
            var root = (FrameworkElement)window.Content;
            double foot = window.Foot.TranslatePoint(default, root).Y;
            double lines = window.Lines.TranslatePoint(new Point(0, window.Lines.ActualHeight), root).Y;
            double right = window.News.TranslatePoint(new Point(0, window.News.ActualHeight), root).Y;
            double scale = ((ScaleTransform)window.Root.LayoutTransform).ScaleY;
            return (VisualRules.ClippedTexts(window.Root), VisualRules.SmallTargets(window.Root, VisualRules.OverlayMinimumTarget / Math.Max(1, scale)), lines - foot, right - foot);
        });

        // The title of a window is not ours to make shorter, and the row says the rest.
        cut.Where(text => !text.Contains("A game whose", StringComparison.Ordinal)).ShouldBeEmpty();
        small.ShouldBeEmpty();
        overlap.ShouldBeLessThan(0, "the lines must end before the hints");
        overlapRight.ShouldBeLessThan(0, "the choices must end before the hints");
    }

    [Fact]
    public void The_controller_moves_and_chooses()
    {
        var (first, moved, chosen) = Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            var pad = new ScriptedGamepadReader();
            using var host = new RescueHost(isStreamWaiting: true, pad, NullDiagnosticLog.Instance);
            Finish(host);
            string? before = SelectedOf(host.Window);
            Tap(host, pad, GamepadButtons.DPadDown);
            Tap(host, pad, GamepadButtons.DPadDown);
            string? after = SelectedOf(host.Window);
            Tap(host, pad, GamepadButtons.A);
            return (before, after, host.Choice.IsCompleted ? host.Choice.Result : (RescueAction?)null);
        });

        first.ShouldBe("Open Playnite");
        moved.ShouldBe("End the stream");
        chosen.ShouldBe(RescueAction.Leave);
    }

    [Fact]
    public void A_click_chooses_what_was_clicked()
    {
        var chosen = Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            using var host = new RescueHost(isStreamWaiting: true, new ScriptedGamepadReader(), NullDiagnosticLog.Instance);
            Finish(host);
            Click(host, 0);
            return host.Choice.IsCompleted ? host.Choice.Result : (RescueAction?)null;
        });

        chosen.ShouldBe(RescueAction.OpenPlaynite);
    }

    [Fact]
    public void The_stuck_game_is_closed_after_the_question_and_the_screen_stays()
    {
        var programs = new FakePrograms(Program(200, "Charlie", StuckReason.WasFrozen));
        var (question, closed, texts, isOver) = Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            var pad = new ScriptedGamepadReader();
            using var host = new RescueHost(isStreamWaiting: true, pad, NullDiagnosticLog.Instance);
            Finish(host);

            // As in the app, whose window goes on in its own thread after a wait.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            host.Offer(programs, () => Task.CompletedTask);
            Pump(() => host.Window.Actions.Children.Count == 4).ShouldBeTrue("the game is offered");
            Tap(host, pad, GamepadButtons.DPadDown);
            Tap(host, pad, GamepadButtons.A);
            string asked = host.Window.Question.Text;
            Tap(host, pad, GamepadButtons.A);
            Pump(() => host.Window.Actions.Children.Count == 3).ShouldBeTrue("it is not offered any more");
            return (asked, programs.Closed.Count, TextsOf(host.Window), host.Choice.IsCompleted);
        });

        question.ShouldBe("Close Charlie?");
        closed.ShouldBe(1);
        texts.ShouldContain("Closed: Charlie");
        isOver.ShouldBeFalse();
    }

    [Theory]
    [InlineData(false, "Report saved on the PC")]
    [InlineData(true, "The report was not made")]
    public void The_report_says_how_it_went_and_leaving_waits_for_it(bool fails, string news)
    {
        var (early, texts, isOver) = Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            var written = new TaskCompletionSource();
            using var host = new RescueHost(isStreamWaiting: false, new ScriptedGamepadReader(), NullDiagnosticLog.Instance);
            Finish(host);

            // As in the app, whose window goes on in its own thread after a wait.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            host.Offer(new FakePrograms(), () => written.Task);
            Click(host, 0);
            Click(host, 1);
            Task finished = host.FinishAsync();
            bool isEarly = finished.IsCompleted;
            if (fails)
            {
                written.SetException(new IOException("full"));
            }
            else
            {
                written.SetResult();
            }

            Pump(() => finished.IsCompleted).ShouldBeTrue("it is over");
            return (isEarly, TextsOf(host.Window), host.Choice.IsCompleted);
        });

        early.ShouldBeFalse();
        texts.ShouldContain(news);
        isOver.ShouldBeTrue();
    }

    [Fact]
    public void With_the_stream_gone_no_one_chooses_and_the_window_goes_away()
    {
        var (chosen, isVisible) = Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            using var host = new RescueHost(isStreamWaiting: true, new ScriptedGamepadReader(), NullDiagnosticLog.Instance);
            host.Leave();
            return (host.Choice.IsCompleted ? host.Choice.Result : (RescueAction?)null, host.Window.IsVisible);
        });

        chosen.ShouldBe(RescueAction.Leave);
        isVisible.ShouldBeFalse();
    }

    [Fact]
    public void Closing_the_window_leaves()
    {
        var chosen = Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            using var host = new RescueHost(isStreamWaiting: true, new ScriptedGamepadReader(), NullDiagnosticLog.Instance);
            new System.Windows.Interop.WindowInteropHelper(host.Window).EnsureHandle();
            host.Window.Close();
            return host.Choice.IsCompleted ? host.Choice.Result : (RescueAction?)null;
        });

        chosen.ShouldBe(RescueAction.Leave);
    }

    private static void Finish(RescueHost host)
    {
        foreach (var line in RescueLine.All)
        {
            host.Show(line with { Status = RescueStatus.NothingToDo, Note = "Error" });
        }
    }

    /// <summary>Lets the window work until <paramref name="done"/> or the time is up.</summary>
    private static bool Pump(Func<bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!done() && DateTime.UtcNow < deadline)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
            timer.Tick += (_, _) => frame.Continue = false;
            timer.Start();
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }

        return done();
    }

    private static void Click(RescueHost host, int button) =>
        host.Window.Actions.Children.OfType<Button>().ElementAt(button).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static StuckProgram Program(int id, string title, StuckReason reason) =>
        new(new DesktopWindow(id, title, new ProcessIdentity(id, "game" + id, DateTimeOffset.UnixEpoch), false, false), reason);

    private static void Tap(RescueHost host, ScriptedGamepadReader pad, GamepadButtons button)
    {
        pad.Hold(button);
        host.ReadControllers();
        pad.Release();
        host.ReadControllers();
    }

    private static string? SelectedOf(RescueWindow window) => window.Actions.Children.OfType<Button>()
        .Where(Selector.GetIsSelected)
        .Select(System.Windows.Automation.AutomationProperties.GetName)
        .SingleOrDefault();

    private static List<string> TextsOf(RescueWindow window)
    {
        Arrange(window, _screen);
        return [.. All(window.Root).OfType<TextBlock>().Select(block => block.Text)];
    }

    private static IEnumerable<DependencyObject> All(DependencyObject root)
    {
        yield return root;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            foreach (var child in All(VisualTreeHelper.GetChild(root, i)))
            {
                yield return child;
            }
        }
    }

    private static RenderTargetBitmap Draw(string scene, string theme, int dpi = 96)
    {
        Sta.UseTheme(theme);
        Sta.UseTexts(longer: false);
        var window = new RescueWindow(SceneOf(scene));
        Arrange(window, _screen);
        return PageLayout.Picture((FrameworkElement)window.Content, dpi, _screen);
    }

    private static void Arrange(RescueWindow window, Size size)
    {
        window.ScaleTo(size.Width, size.Height);
        var content = (FrameworkElement)window.Content;
        content.Measure(size);
        content.Arrange(new Rect(size));
        content.UpdateLayout();
    }

    private static RescueScreen SceneOf(string scene)
    {
        var screen = Over(isStreamWaiting: scene != "NoStream");
        switch (scene)
        {
            case "Working":
                screen.Show(new RescueLine(RescueTask.Pc, RescueStatus.Working));
                screen.Show(new RescueLine(RescueTask.Rtss));
                screen.Show(new RescueLine(RescueTask.App));
                break;
            case "Back":
                screen.Show([Program(200, "Charlie", StuckReason.WasFrozen)]);
                break;
            case "NoStream":
                screen.Show(new RescueNews(RescueNewsKind.Reported));
                break;
            case "Programs" or "Question":
                screen.Show(
                [
                    Program(1, "A game whose window has a very, very long title that goes on and on", StuckReason.WasFrozen),
                    Program(2, "Playnite", StuckReason.NotResponding),
                    Program(3, "Launcher", StuckReason.OpenedInTheStream),
                    Program(4, "Store", StuckReason.OpenedInTheStream),
                ]);
                screen.Choose(new RescueChoice(RescueAction.ClosePrograms));
                if (scene == "Question")
                {
                    screen.Choose(screen.Choices[0]);
                }

                break;
            case "InPart":
                screen.Show(new RescueNews(RescueNewsKind.NotAllowed, "Charlie"));
                screen.Show(new RescueLine(RescueTask.Pc, RescueStatus.Failed, nameof(RestoreStatus.Failed), [new UserNotice(UserNotice.NotRestored, "hdr"), new UserNotice(UserNotice.NotRestored, "fps")]));
                screen.Show(new RescueLine(RescueTask.Rtss, RescueStatus.Failed, nameof(RescueRtss.DidNotOpen)));
                break;
            case "NotBack":
                screen.Show(new RescueLine(RescueTask.TakeOver, RescueStatus.Failed, nameof(AppTakeoverResult.StillOpen)));
                foreach (var task in new[] { RescueTask.Frozen, RescueTask.Pc, RescueTask.Rtss, RescueTask.App })
                {
                    screen.Show(new RescueLine(task, RescueStatus.Skipped));
                }

                break;
        }

        return screen;
    }

    /// <summary>What the person closes is not there the next time.</summary>
    private sealed class FakePrograms(params StuckProgram[] programs) : IStuckPrograms
    {
        public List<StuckProgram> Closed { get; } = [];

        public Task<IReadOnlyList<StuckProgram>> FindAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StuckProgram>>([.. programs.Except(Closed)]);

        public Task<WindowActionStatus> CloseAsync(StuckProgram program, CancellationToken cancellationToken)
        {
            Closed.Add(program);
            return Task.FromResult(WindowActionStatus.Ended);
        }
    }

    private static RescueScreen Over(bool isStreamWaiting)
    {
        var screen = new RescueScreen(isStreamWaiting);
        screen.Show(new RescueLine(RescueTask.TakeOver, RescueStatus.Done, nameof(AppTakeoverResult.Ended)));
        screen.Show(new RescueLine(RescueTask.Frozen, RescueStatus.Done, nameof(ResumeResult.Resumed)));
        screen.Show(new RescueLine(RescueTask.Pc, RescueStatus.Done, nameof(RestoreStatus.Restored)));
        screen.Show(new RescueLine(RescueTask.Rtss, RescueStatus.NothingToDo, nameof(RescueRtss.Open)));
        screen.Show(new RescueLine(RescueTask.App, RescueStatus.Done, "Open"));
        return screen;
    }
}
