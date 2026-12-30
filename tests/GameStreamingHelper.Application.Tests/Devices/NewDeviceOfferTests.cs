using GameStreamingHelper.Application.Devices;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Devices;

/// <summary>The offer of a profile to the device of the stream (E26, addendum E26 of
/// docs/adr/0023-salvar-no-perfil-pelo-overlay.md).</summary>
public sealed class NewDeviceOfferTests : IDisposable
{
    private const string FilePath = "devices.json";
    private const string Device = "Fire TV";

    private readonly FakeSettingsFileStore _store = new();
    private readonly DeviceRegistry _devices;
    private readonly CurrentSettingsHolder _settings = new(new AppSettings { SchemaVersion = 1, Profiles = [ProfileForm.BlankForDevice("TV") with { Id = "tv" }] });
    private readonly NewDeviceOffer _offer;
    private bool _on = true;

    public NewDeviceOfferTests()
    {
        _devices = new DeviceRegistry(_store, FilePath);
        _offer = new NewDeviceOffer(_devices, _settings, () => _on, NullDiagnosticLog.Instance);
    }

    public void Dispose() => _devices.Dispose();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private async Task ConnectAsync(string name = Device)
    {
        await _devices.RecordConnectionAsync(name, "TV", default, Token);
        _offer.StreamStarting(name);
    }

    [Fact]
    public async Task A_new_device_gets_the_offer_for_the_whole_stream()
    {
        _offer.Device.ShouldBeNull();
        await ConnectAsync();

        _offer.Device.ShouldBe(Device);
        await _offer.ShownAsync(Token);
        _offer.Device.ShouldBe(Device);
    }

    [Fact]
    public async Task Shown_twice_in_a_stream_counts_once()
    {
        await ConnectAsync();
        await _offer.ShownAsync(Token);
        await _offer.ShownAsync(Token);

        _devices.Devices[0].ProfileOffers.ShouldBe(1);
    }

    [Fact]
    public async Task Ignored_in_three_streams_it_stops()
    {
        for (int stream = 0; stream < 3; stream++)
        {
            await ConnectAsync();
            _offer.Device.ShouldBe(Device);
            await _offer.ShownAsync(Token);
            _offer.Device.ShouldBe(Device);
        }

        await ConnectAsync();

        _offer.Device.ShouldBeNull();
    }

    [Fact]
    public async Task A_stream_where_it_never_showed_does_not_count()
    {
        for (int stream = 0; stream < 5; stream++)
        {
            await ConnectAsync();
        }

        _offer.Device.ShouldBe(Device);
        _devices.Devices[0].ProfileOffers.ShouldBe(0);
    }

    [Fact]
    public async Task A_no_ends_it_now_and_survives_a_restart_of_the_app()
    {
        await ConnectAsync();
        await _offer.DeclineAsync(Token);

        _offer.Device.ShouldBeNull();
        using var reloaded = new DeviceRegistry(_store, FilePath);
        await reloaded.LoadAsync(Token);
        reloaded.Devices[0].ProfileDeclined.ShouldBeTrue();
        await ConnectAsync();
        _offer.Device.ShouldBeNull();
    }

    [Fact]
    public async Task A_profile_made_meanwhile_ends_it()
    {
        await ConnectAsync();
        _settings.Publish(_settings.Current with { Profiles = [.. _settings.Current.Profiles, ProfileForm.BlankForDevice(Device) with { Id = "fire" }] });

        _offer.Device.ShouldBeNull();
    }

    [Fact]
    public async Task The_next_stream_is_of_another_device()
    {
        await ConnectAsync();
        await ConnectAsync("TV");

        _offer.Device.ShouldBeNull();
        await _offer.ShownAsync(Token);
        await _offer.DeclineAsync(Token);
        _devices.Devices.ShouldAllBe(device => device.ProfileOffers == 0 && !device.ProfileDeclined);
    }

    [Fact]
    public async Task With_the_switch_off_there_is_no_offer_and_turning_it_on_brings_it()
    {
        _on = false;
        await ConnectAsync();
        _offer.Device.ShouldBeNull();
        await _offer.ShownAsync(Token);
        _devices.Devices[0].ProfileOffers.ShouldBe(0);

        _on = true;
        _offer.Device.ShouldBe(Device);
    }

    [Fact]
    public async Task The_file_of_before_still_loads_and_an_unanswered_device_writes_nothing_new()
    {
        _store.Seed(FilePath, """{ "schemaVersion": 1, "devices": [ { "name": "Fire TV", "firstSeen": "2026-12-01T10:00:00+00:00", "lastSeen": "2026-12-01T10:00:00+00:00", "connectionCount": 7 } ] }""");
        await _devices.LoadAsync(Token);
        await ConnectAsync();

        _offer.Device.ShouldBe(Device);
        _devices.Devices[0].ConnectionCount.ShouldBe(8);
        _devices.Devices[0].ProfileDeclined.ShouldBeFalse();
    }
}
