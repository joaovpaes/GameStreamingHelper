using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.Domain.Devices;

/// <summary>When a device without a profile of its own is offered one (E26, addendum E26 of
/// docs/adr/0023-salvar-no-perfil-pelo-overlay.md). Pure, so it is tested alone.</summary>
public static class ProfileOffer
{
    /// <summary>In how many streams it is offered when nobody answers.</summary>
    public const int MaxOffers = 3;

    /// <summary>The name of the device to offer a profile to; null for no offer. A device with no record gets none: the
    /// answer would have nowhere to be kept, and the app would ask forever.</summary>
    public static string? DeviceFor(IReadOnlyList<ClientProfile> profiles, IReadOnlyList<KnownDevice> devices, string? clientName) =>
        KnownDevices.Find(devices, clientName) is { ProfileDeclined: false, ProfileOffers: < MaxOffers } device
        && ClientProfileSelector.FindByClientName(profiles, clientName) is null
            ? device.Name
            : null;
}
