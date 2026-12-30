using GameStreamingHelper.Application.DesktopWindows;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Application.Tests.CloseGame;
using GameStreamingHelper.Application.Tests.DesktopWindows;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Rescue;

/// <summary>Which programs the rescue mode offers to close, and how each one is closed (docs/adr/0027, decision of E13).</summary>
public sealed class StuckProgramsTests
{
    private static readonly DateTimeOffset _streamStart = new(2026, 12, 30, 20, 0, 0, TimeSpan.Zero);

    private readonly FakeGameEnvironment _env = new();
    private readonly FakeDesktopWindowList _desktop;
    private readonly ListDiagnosticLog _log = new();
    private readonly ProcessIdentity _playnite;
    private readonly ProcessIdentity _store;
    private readonly ProcessIdentity _game;
    private readonly ProcessIdentity _browser;

    public StuckProgramsTests()
    {
        _desktop = new FakeDesktopWindowList(_env);
        _browser = _env.Start(300, "browser", _streamStart.AddHours(-1));
        _playnite = _env.Start(100, "Playnite.FullscreenApp", _streamStart.AddSeconds(2));
        _store = _env.Start(150, "store", _streamStart.AddMinutes(1));
        _game = _env.Start(200, "Charlie", _streamStart.AddMinutes(2));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task What_the_stream_opened_is_offered_the_newest_first()
    {
        Show(_browser);
        Show(_playnite);
        Show(_store);
        Show(_game);

        (await FindAsync(New())).ShouldBe([(_game, StuckReason.OpenedInTheStream), (_store, StuckReason.OpenedInTheStream)]);
    }

    [Fact]
    public async Task What_does_not_answer_comes_first_even_opened_before_the_stream()
    {
        Show(_game);
        Show(_browser, notResponding: true);

        (await FindAsync(New())).ShouldBe([(_browser, StuckReason.NotResponding), (_game, StuckReason.OpenedInTheStream)]);
    }

    [Fact]
    public async Task The_game_that_was_frozen_says_so_and_is_there_once()
    {
        // It still looks stuck to Windows for a while after it was let go.
        Show(_game, notResponding: true);
        Show(_game);

        (await FindAsync(New(new RescueMemory(_streamStart, _game)))).ShouldBe([(_game, StuckReason.WasFrozen)]);
    }

    [Fact]
    public async Task With_no_stream_known_only_what_does_not_answer_is_offered()
    {
        Show(_game);
        Show(_browser, notResponding: true);

        (await FindAsync(New(RescueMemory.Nothing))).ShouldBe([(_browser, StuckReason.NotResponding)]);
    }

    [Theory]
    [InlineData("sunshine")]
    [InlineData("explorer")]
    [InlineData("GameStreamingHelper")]
    [InlineData("kept")]
    public async Task Windows_Sunshine_this_app_and_the_protected_names_are_never_offered(string name)
    {
        Show(_env.Start(400, name, _streamStart.AddMinutes(1)), notResponding: true);

        (await FindAsync(New())).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_program_of_Windows_opened_before_the_stream_is_not_offered()
    {
        Show(_browser, notResponding: true, inWindowsFolder: true);

        (await FindAsync(New())).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public async Task Playnite_is_offered_only_stuck_and_with_no_stream_of_its_own(bool notResponding, bool mayEndPlaynite, int offered)
    {
        Show(_playnite, notResponding);

        (await FindAsync(New(mayEndPlaynite: mayEndPlaynite))).Count.ShouldBe(offered);
    }

    [Fact]
    public async Task One_that_answers_is_asked_first()
    {
        Show(_game);
        _env.ClosesPolitely.Add(_game.Id);
        var programs = New();

        (await programs.CloseAsync(await OnlyAsync(programs), Token)).ShouldBe(WindowActionStatus.Gone);

        _env.Calls.ShouldBe(["closeWindow:200:2000", "wait:200:5000"]);
    }

    [Fact]
    public async Task One_that_does_not_leave_when_asked_is_ended()
    {
        Show(_game);
        var programs = New();

        (await programs.CloseAsync(await OnlyAsync(programs), Token)).ShouldBe(WindowActionStatus.Ended);

        _env.Calls.ShouldBe(["closeWindow:200:2000", "wait:200:5000", "killTree:200"]);
    }

    [Fact]
    public async Task One_that_does_not_answer_is_ended_at_once()
    {
        Show(_game, notResponding: true);
        var programs = New();

        (await programs.CloseAsync(await OnlyAsync(programs), Token)).ShouldBe(WindowActionStatus.Ended);

        _env.Calls.ShouldBe(["killTree:200"]);
    }

    [Fact]
    public async Task One_that_was_open_before_the_stream_ends_alone()
    {
        Show(_browser, notResponding: true);
        var programs = New();

        (await programs.CloseAsync(await OnlyAsync(programs), Token)).ShouldBe(WindowActionStatus.Ended);

        _env.Calls.ShouldBe(["killOne:300"]);
    }

    [Fact]
    public async Task One_that_runs_as_administrator_is_ended_by_the_scheduled_task()
    {
        Show(_game, elevated: true);
        _env.AllowTask();
        var programs = New();

        (await programs.CloseAsync(await OnlyAsync(programs), Token)).ShouldBe(WindowActionStatus.Ended);

        _env.Calls.ShouldContain("task:kill:200");
        _env.Calls.ShouldNotContain("task:close:200");
    }

    [Fact]
    public async Task One_that_resists_is_told()
    {
        Show(_game, notResponding: true);
        _env.Unkillable.Add(_game.Id);
        var programs = New();

        (await programs.CloseAsync(await OnlyAsync(programs), Token)).ShouldBe(WindowActionStatus.Failed);
    }

    [Theory]
    [InlineData(false, WindowActionStatus.Ended)]
    [InlineData(true, WindowActionStatus.Failed)]
    public async Task Playnite_ends_alone_and_what_it_opened_stays(bool resists, WindowActionStatus status)
    {
        Show(_playnite, notResponding: true);
        if (resists)
        {
            _env.Unkillable.Add(_playnite.Id);
        }

        var programs = New(mayEndPlaynite: true);

        (await programs.CloseAsync(await OnlyAsync(programs), Token)).ShouldBe(status);

        _env.Calls.ShouldBe(["killOne:100"]);
    }

    [Fact]
    public async Task Playnite_that_answers_again_is_left_alone()
    {
        Show(_playnite, notResponding: true);
        var programs = New(mayEndPlaynite: true);
        var stuck = await OnlyAsync(programs);
        _desktop.Windows[0] = _desktop.Windows[0] with { NotResponding = false };

        (await programs.CloseAsync(stuck, Token)).ShouldBe(WindowActionStatus.Gone);

        _env.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task The_log_has_no_title()
    {
        Show(_game, notResponding: true);
        Show(_playnite, notResponding: true);
        var programs = New(mayEndPlaynite: true);
        foreach (var program in await programs.FindAsync(Token))
        {
            await programs.CloseAsync(program, Token);
        }

        _log.Entries.ShouldNotBeEmpty();
        _log.Entries.ShouldNotContain(entry => entry.Message.Contains("Secret", StringComparison.Ordinal));
    }

    private void Show(ProcessIdentity process, bool notResponding = false, bool elevated = false, bool inWindowsFolder = false) =>
        _desktop.Windows.Add(new DesktopWindow((process.Id * 10) + _desktop.Windows.Count(window => window.Process == process), "Secret title", process, elevated, false)
        {
            InWindowsFolder = inWindowsFolder,
            NotResponding = notResponding,
        });

    private StuckPrograms New(RescueMemory? memory = null, bool mayEndPlaynite = false)
    {
        memory ??= new RescueMemory(_streamStart, null);
        var settings = new CurrentSettingsHolder(AppSettings.CreateDefault() with
        {
            Launcher = new LauncherSettings { ProcessNames = ["Playnite.FullscreenApp"] },
            Controller = new ControllerSettings { CloseGame = new CloseGameSettings { ProtectedNames = ["kept"] } },
        });
        var actions = new WindowActionService(
            _desktop, _env, _env, settings, _ => Task.FromResult<DateTimeOffset?>(memory.StreamStart ?? _streamStart.AddHours(1)), _env, _log);
        return new StuckPrograms(_desktop, _env, _env, actions, memory, mayEndPlaynite, _log);
    }

    private static async Task<List<(ProcessIdentity, StuckReason)>> FindAsync(StuckPrograms programs) =>
        [.. (await programs.FindAsync(Token)).Select(program => (program.Window.Process!, program.Reason))];

    private static async Task<StuckProgram> OnlyAsync(StuckPrograms programs) => (await programs.FindAsync(Token)).ShouldHaveSingleItem();
}
