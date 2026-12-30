using GameStreamingHelper.Application.Devices;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Overlay;

/// <summary>E26: the overlay offers a profile to the device of the stream that has none (addendum E26 of
/// docs/adr/0023-salvar-no-perfil-pelo-overlay.md).</summary>
public sealed class OverlayNewDeviceTests : OverlayHostTest
{
    private const string Device = "Fire TV";

    private readonly DeviceRegistry _devices = new(new FakeSettingsFileStore(), "devices.json");
    private bool _on = true;

    private IReadOnlyList<ClientProfile> Saved => Services.Settings.Current.Profiles;

    /// <summary>A stream of <paramref name="device"/> with the default profile, and the overlay not open yet.</summary>
    private async Task ConnectAsync(string device = Device, string? offeredTo = null)
    {
        Start(clientName: device);
        Services.Settings.Publish(Services.Settings.Current with { DefaultProfileId = "tv-4k" });
        await _devices.RecordConnectionAsync(offeredTo ?? device, "TV 4K", default, TestContext.Current.CancellationToken);
        Services.NewDevice = new NewDeviceOffer(_devices, Services.Settings, () => _on, Services.Lines);
        Services.NewDevice.StreamStarting(offeredTo ?? device);
    }

    /// <summary>Opens it and lets the half second when no button counts go by.</summary>
    private void OpenAndRead()
    {
        Host.Open();
        Step();
        Step();
        Clock.Advance(TimeSpan.FromMilliseconds(500));
        Step();
    }

    private void CloseOverlay()
    {
        Host.Close();
        Step();
        Clock.Advance(TimeSpan.FromSeconds(3));
        Host.IsOpen.ShouldBeFalse();
    }

    [Fact]
    public async Task The_question_is_up_when_the_overlay_opens_and_A_makes_the_profile()
    {
        await ConnectAsync();
        OpenAndRead();

        Surface.Model!.NewProfileOffered.ShouldBeTrue();
        _devices.Devices[0].ProfileOffers.ShouldBe(1);
        Press(GamepadButtons.A);

        Saved.Count.ShouldBe(3);
        Saved[2].Match.ClientNames.ShouldBe([Device]);
        Journal.ShouldContain("app:change:fire-tv");
        Services.NewDevice!.Device.ShouldBeNull();
        _devices.Devices[0].ProfileDeclined.ShouldBeFalse();
    }

    [Fact]
    public async Task B_makes_nothing_says_where_to_find_it_and_is_not_asked_again()
    {
        Desktop.Texts["Overlay.NewDevice.Declined"] = "later, on the Profiles tab";
        await ConnectAsync();
        OpenAndRead();
        Press(GamepadButtons.B);

        Host.IsOpen.ShouldBeTrue();
        Saved.Count.ShouldBe(2);
        Surface.View!.Note.ShouldBe("later, on the Profiles tab");
        _devices.Devices[0].ProfileDeclined.ShouldBeTrue();

        CloseOverlay();
        OpenAndRead();
        Surface.Model!.NewProfile.ShouldBeNull();
        Surface.Model.Profiles!.NewProfileDevice.ShouldBe(Device, "the row of the Profiles tab stays");
    }

    [Theory]
    [InlineData(GamepadButtons.A)]
    [InlineData(GamepadButtons.B)]
    public async Task A_press_meant_for_something_else_is_no_answer(GamepadButtons button)
    {
        await ConnectAsync();
        Host.Open();
        Step();
        Step();
        Surface.Model!.NewProfileOffered.ShouldBeTrue();

        Press(button);

        Surface.Model.NewProfileOffered.ShouldBeTrue();
        Saved.Count.ShouldBe(2);
        _devices.Devices[0].ProfileDeclined.ShouldBeFalse();
    }

    [Fact]
    public async Task A_button_still_down_when_the_half_second_ends_is_no_answer_either()
    {
        await ConnectAsync();
        Host.Open();
        Step();
        Services.Gamepad.Held = GamepadButtons.B;
        Step();
        Clock.Advance(TimeSpan.FromMilliseconds(600));
        Step();
        Step();

        Surface.Model!.NewProfileOffered.ShouldBeTrue();
        Host.IsOpen.ShouldBeTrue();
    }

    [Fact]
    public async Task Without_an_answer_it_is_up_again_and_counts_once_in_the_stream()
    {
        await ConnectAsync();
        OpenAndRead();
        CloseOverlay();

        OpenAndRead();

        Surface.Model!.NewProfileOffered.ShouldBeTrue();
        _devices.Devices[0].ProfileOffers.ShouldBe(1);
    }

    [Fact]
    public async Task A_profile_that_could_not_be_written_is_offered_again()
    {
        await ConnectAsync();
        OpenAndRead();
        Services.SaveError = new IOException("disk full");
        Press(GamepadButtons.A);
        Saved.Count.ShouldBe(2);
        CloseOverlay();

        OpenAndRead();

        Surface.Model!.NewProfileOffered.ShouldBeTrue();
    }

    [Fact]
    public async Task With_the_switch_off_the_overlay_opens_as_before()
    {
        _on = false;
        await ConnectAsync();
        OpenAndRead();

        Surface.Model!.NewProfile.ShouldBeNull();
        _devices.Devices[0].ProfileOffers.ShouldBe(0);
    }

    [Fact]
    public async Task An_offer_for_another_device_is_not_shown()
    {
        await ConnectAsync(offeredTo: "Celular");
        OpenAndRead();

        Surface.Model!.NewProfile.ShouldBeNull();
    }
}
