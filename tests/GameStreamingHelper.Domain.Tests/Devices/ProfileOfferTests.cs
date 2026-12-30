using GameStreamingHelper.Domain.Devices;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Devices;

/// <summary>When a device without a profile of its own is offered one (E26, addendum E26 of
/// docs/adr/0023-salvar-no-perfil-pelo-overlay.md).</summary>
public class ProfileOfferTests
{
    private static readonly DateTimeOffset _t0 = new(2026, 12, 30, 20, 0, 0, TimeSpan.Zero);

    private static readonly IReadOnlyList<ClientProfile> _profiles =
    [
        ProfileForm.BlankForDevice("TV") with { Id = "tv" },
    ];

    private static readonly IReadOnlyList<KnownDevice> _connected = KnownDevices.Record([], "Fire TV", "TV", _t0);

    [Fact]
    public void A_device_with_no_profile_is_offered_one() =>
        ProfileOffer.DeviceFor(_profiles, _connected, " fire tv ").ShouldBe("Fire TV");

    [Fact]
    public void A_device_with_its_own_profile_is_not()
    {
        var devices = KnownDevices.Record([], "TV", "TV", _t0);

        ProfileOffer.DeviceFor(_profiles, devices, "tv").ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void A_device_that_did_not_say_its_name_is_not(string? name) =>
        ProfileOffer.DeviceFor(_profiles, _connected, name).ShouldBeNull();

    [Fact]
    public void Without_a_record_of_the_device_there_is_no_offer()
    {
        // The answer would have nowhere to be kept, and the app would ask forever.
        ProfileOffer.DeviceFor(_profiles, [], "Fire TV").ShouldBeNull();
    }

    [Fact]
    public void A_no_is_for_good_and_only_for_that_device()
    {
        var devices = KnownDevices.Record(_connected, "Celular", "TV", _t0);
        devices = KnownDevices.DeclineProfile(devices, "FIRE TV");
        devices = KnownDevices.Record(devices, "Fire TV", "TV", _t0.AddDays(1));

        ProfileOffer.DeviceFor(_profiles, devices, "Fire TV").ShouldBeNull();
        ProfileOffer.DeviceFor(_profiles, devices, "Celular").ShouldBe("Celular");
    }

    [Fact]
    public void An_offer_nobody_answers_stops_after_three_streams()
    {
        var devices = _connected;
        for (int stream = 0; stream < ProfileOffer.MaxOffers; stream++)
        {
            ProfileOffer.DeviceFor(_profiles, devices, "Fire TV").ShouldBe("Fire TV");
            devices = KnownDevices.CountProfileOffer(devices, "fire tv");
        }

        ProfileOffer.MaxOffers.ShouldBe(3);
        ProfileOffer.DeviceFor(_profiles, devices, "Fire TV").ShouldBeNull();
    }

    [Fact]
    public void A_forgotten_device_starts_over()
    {
        var devices = KnownDevices.Forget(KnownDevices.DeclineProfile(_connected, "Fire TV"), "Fire TV");
        devices = KnownDevices.Record(devices, "Fire TV", "TV", _t0.AddDays(1));

        ProfileOffer.DeviceFor(_profiles, devices, "Fire TV").ShouldBe("Fire TV");
    }

    [Fact]
    public void What_is_noted_about_the_offer_does_not_change_the_rest_of_the_record()
    {
        var devices = KnownDevices.DeclineProfile(KnownDevices.CountProfileOffer(_connected, "Fire TV"), "Fire TV");

        devices.ShouldBe([_connected[0] with { ProfileOffers = 1, ProfileDeclined = true }]);
        KnownDevices.DeclineProfile(_connected, "outro").ShouldBe(_connected);
    }
}
