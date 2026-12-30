using GameStreamingHelper.Application.Devices;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain.Session;

namespace GameStreamingHelper.Application.Overlay;

/// <summary>
/// The offer of a profile to a device that has none (E26, addendum E26 of docs/adr/0023-salvar-no-perfil-pelo-overlay.md):
/// the question of "Create profile" is already up when the overlay opens. Who gets it, and what was answered, is in
/// <see cref="NewDeviceOffer"/>; A goes on through <see cref="OverlayProfileSaving"/>. Everything here runs on the overlay's
/// thread.
/// </summary>
internal sealed class OverlayNewDevice(IOverlayServices host, OverlayHostLog log, OverlayPresenter screen)
{
    /// <summary>For how long the question takes no answer: a press already on its way was meant for something else.</summary>
    private static readonly TimeSpan _readingTime = TimeSpan.FromMilliseconds(500);

    private TimeSpan? _seenAt;

    /// <summary>A new opening.</summary>
    public void Begin() => _seenAt = null;

    /// <summary>Puts the question up when there is an offer for this device.</summary>
    public void Offer(ClientRequest client)
    {
        if (host.NewDevice?.Device is { } device && string.Equals(device, client.Name?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            screen.Model.OfferNewProfile();
        }
    }

    /// <summary>True while the question is up and still takes no answer. Asked at each frame the person can see: the time, and
    /// the offer of this stream, count from the first one.</summary>
    public bool TooSoonToAnswer(TimeSpan now)
    {
        if (!screen.Model.NewProfileOffered)
        {
            return false;
        }

        if (_seenAt is null)
        {
            _seenAt = now;
            host.NewDevice?.ShownAsync(CancellationToken.None).Observe(log, "devices", "count the offer of a profile");
        }

        return now - _seenAt < _readingTime;
    }

    /// <summary>B on the question.</summary>
    public void Decline()
    {
        host.NewDevice?.DeclineAsync(CancellationToken.None).Observe(log, "devices", "keep the answer to the offer of a profile");
        screen.Say(OverlayNoteKind.Info, "Overlay.NewDevice.Declined");
    }
}
