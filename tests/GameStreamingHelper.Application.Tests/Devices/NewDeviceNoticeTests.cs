using GameStreamingHelper.Application.Devices;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Application.Tests.Controller;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Devices;

/// <summary>When the card about the new device is on screen (E26, addendum E26 of
/// docs/adr/0023-salvar-no-perfil-pelo-overlay.md).</summary>
public sealed class NewDeviceNoticeTests : IDisposable
{
    private const string Device = "Fire TV";

    private static readonly ClientProfile _tv = ProfileForm.BlankForDevice("TV") with { Id = "tv" };

    /// <summary>A stream with the profile applied, the curtain gone and Playnite with no game.</summary>
    private static readonly LiveSession _playnite = new()
    {
        Stream = new LiveStreamFacts(Device, "TV", Curtain: true, Applied: true),
        Game = new LiveGameFacts { FollowedByPlaynite = false },
    };

    private static readonly Dictionary<string, LiveSession> _notNow = new()
    {
        ["profile not applied yet"] = _playnite with { Stream = _playnite.Stream! with { Applied = false } },
        ["curtain"] = _playnite with { Screens = LiveScreens.Curtain },
        ["waiting for the controller"] = _playnite with { Screens = LiveScreens.ControllerWait },
        ["closing a game"] = _playnite with { Screens = LiveScreens.CloseGameAlert },
        ["game running"] = _playnite with { Game = new LiveGameFacts { FollowedByPlaynite = true } },
        ["game on screen that Playnite let go"] = _playnite with
        {
            Game = new LiveGameFacts { FollowedByPlaynite = false, Window = new LiveGameWindow(new ProcessIdentity(7, "game", DateTimeOffset.UnixEpoch), 70) },
        },
        ["desktop mode"] = _playnite with { Desktop = true },
        ["ending the session"] = _playnite with { Ending = new LiveEnding(EndSessionStage.ClosingGame, WithGame: true) },
    };

    private readonly DeviceRegistry _devices = new(new FakeSettingsFileStore(), "devices.json");
    private readonly CurrentSettingsHolder _settings = new(new AppSettings { SchemaVersion = 1, Profiles = [_tv] });
    private readonly ScriptedGamepadReader _reader = new();
    private readonly ManualTimeProvider _time = new();
    private readonly ListDiagnosticLog _log = new();
    private readonly NewDeviceOffer _offer;
    private readonly NewDeviceNotice _notice;
    private bool _on = true;
    private bool _gameOpen;
    private int _asked;

    public NewDeviceNoticeTests()
    {
        _offer = new NewDeviceOffer(_devices, _settings, () => _on, _log);
        _notice = new NewDeviceNotice(
            _offer,
            _reader,
            _settings,
            () =>
            {
                _asked++;
                return _gameOpen;
            },
            _time,
            _log);
        _reader.Connect(1, GamepadButtons.None);
    }

    public static TheoryData<string> NotNow => [.. _notNow.Keys];

    public void Dispose() => _devices.Dispose();

    [Fact]
    public async Task It_shows_the_device_and_the_combo_for_ten_seconds_and_counts_once()
    {
        await StartAsync();
        _notice.Card.ShouldBeNull();

        _notice.Step(_playnite);
        _notice.Card.ShouldBe(new NewDeviceCard(Device, GamepadButtons.LeftThumb | GamepadButtons.RightThumb, 3_000));
        _devices.Devices[0].ProfileOffers.ShouldBe(1);

        _time.AdvanceMilliseconds(9_000);
        _notice.Step(OnScreen());
        _notice.Card.ShouldNotBeNull();

        _time.AdvanceMilliseconds(1_000);
        _notice.Step(OnScreen());
        _notice.Card.ShouldBeNull();
        _notice.IsWatching.ShouldBeFalse();

        // Once in each stream.
        _notice.Step(_playnite);
        _notice.Card.ShouldBeNull();
        _devices.Devices[0].ProfileOffers.ShouldBe(1);
        _log.Entries.ShouldNotContain(entry => entry.Message.Contains(Device, StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(NotNow))]
    public async Task It_waits_while_the_screen_is_not_Playnites(string what)
    {
        await StartAsync();

        _notice.Step(_notNow[what]);
        _notice.Card.ShouldBeNull();
        _notice.IsWatching.ShouldBeTrue();
        _reader.Reads.ShouldBe(0);

        _notice.Step(_playnite);
        _notice.Card.ShouldNotBeNull();
    }

    [Theory]
    [MemberData(nameof(NotNow))]
    public async Task On_screen_it_gives_way_and_does_not_come_back(string what)
    {
        await StartAsync();
        _notice.Step(_playnite);
        LiveSession other = _notNow[what];

        _notice.Step(other with { Screens = other.Screens | LiveScreens.NewDevice });
        if (what == "profile not applied yet")
        {
            // Only another stream does this, and it starts the notice again.
            _notice.Card.ShouldNotBeNull();
            return;
        }

        _notice.Card.ShouldBeNull();
        _notice.Step(_playnite);
        _notice.Card.ShouldBeNull();
    }

    [Fact]
    public async Task With_no_controller_nobody_could_answer_and_it_waits_for_one()
    {
        _reader.Disconnect(1);
        await StartAsync();
        _notice.Step(_playnite);
        _notice.Card.ShouldBeNull();

        _reader.Connect(3, GamepadButtons.None);
        _notice.Step(_playnite);
        _notice.Card.ShouldNotBeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Asking_for_the_overlay_ends_it(bool shown)
    {
        await StartAsync();
        if (shown)
        {
            _notice.Step(_playnite);
        }

        _notice.OverlayAsked();

        _notice.Card.ShouldBeNull();
        _notice.IsWatching.ShouldBeFalse();
        _notice.Step(_playnite);
        _notice.Card.ShouldBeNull();
    }

    [Fact]
    public async Task An_overlay_opened_another_way_ends_it_too()
    {
        await StartAsync();

        _notice.Step(_playnite with { Screens = LiveScreens.Overlay });

        _notice.IsWatching.ShouldBeFalse();
    }

    [Fact]
    public async Task The_end_of_the_stream_ends_it_and_the_next_stream_offers_again()
    {
        await StartAsync();
        _notice.Step(_playnite);
        _notice.StreamEnded();
        _notice.Card.ShouldBeNull();
        _notice.IsWatching.ShouldBeFalse();

        await StartAsync();
        _notice.Step(_playnite);
        _notice.Card.ShouldNotBeNull();
        _devices.Devices[0].ProfileOffers.ShouldBe(2);
    }

    [Fact]
    public async Task With_nothing_to_offer_nothing_is_watched()
    {
        _on = false;
        await StartAsync();

        _notice.IsWatching.ShouldBeFalse();
        _notice.Step(_playnite);
        _reader.Reads.ShouldBe(0);
        _notice.StreamEnded();
        _log.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task Turned_off_or_answered_meanwhile_it_leaves()
    {
        await StartAsync();
        _notice.Step(_playnite);

        _on = false;
        _notice.Step(OnScreen());

        _notice.Card.ShouldBeNull();
        _notice.IsWatching.ShouldBeFalse();
    }

    [Fact]
    public async Task The_combo_is_the_one_of_the_profile_in_use()
    {
        var own = new ComboSettings { Buttons = [GamepadButtons.Back, GamepadButtons.A], HoldMs = 1_500 };
        await StartAsync(_tv with { Controller = new ProfileControllerSettings { OverlayCombo = own } });

        _notice.Step(_playnite);

        _notice.Card.ShouldBe(new NewDeviceCard(Device, GamepadButtons.Back | GamepadButtons.A, 1_500));
    }

    [Fact]
    public async Task With_the_combo_off_there_is_no_card()
    {
        ControllerSettings controller = _settings.Current.Controller;
        _settings.Publish(_settings.Current with { Controller = controller with { Overlay = controller.Overlay with { Enabled = false } } });
        await StartAsync();

        _notice.Step(_playnite);

        _notice.Card.ShouldBeNull();
        _devices.Devices[0].ProfileOffers.ShouldBe(0);
    }

    // Without the curtain nobody asks Playnite whether a game was left open.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task In_a_profile_without_the_curtain_Playnites_file_says_whether_a_game_is_open(bool open)
    {
        _gameOpen = open;
        LiveSession unknown = _playnite with { Game = new LiveGameFacts() };
        await StartAsync();

        _notice.Step(unknown);
        _notice.Step(unknown);

        (_notice.Card is null).ShouldBe(open);
        _asked.ShouldBe(1);
    }

    private static LiveSession OnScreen() => _playnite with { Screens = LiveScreens.NewDevice };

    private async Task StartAsync(ClientProfile? profile = null)
    {
        await _devices.RecordConnectionAsync(Device, "TV", default, TestContext.Current.CancellationToken);
        _offer.StreamStarting(Device);
        _notice.StreamStarted(profile ?? _tv);
    }
}
