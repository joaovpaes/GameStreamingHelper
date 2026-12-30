using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Domain.Devices;
using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.Application.Devices;

/// <summary>
/// The offer of a profile to the device of the stream (E26, addendum E26 of
/// docs/adr/0023-salvar-no-perfil-pelo-overlay.md). Decided once, when the stream starts, and it holds until the next one:
/// the card and the question of the overlay are the same offer. The answer is kept in <c>devices.json</c>. The stream starts
/// on a background thread; everything else comes from the UI thread.
/// </summary>
public sealed class NewDeviceOffer
{
    private readonly DeviceRegistry _devices;
    private readonly CurrentSettingsHolder _settings;
    private readonly Func<bool> _isOn;
    private readonly IDiagnosticLog _log;
    private volatile Offer? _offer;

    /// <param name="devices">The devices that connected, with what was answered.</param>
    /// <param name="settings">The profiles, read at every look: one made meanwhile ends the offer.</param>
    /// <param name="isOn">The switch, read at every look.</param>
    /// <param name="log">Where the offer and the answer are told, never with the device's name (P11).</param>
    public NewDeviceOffer(DeviceRegistry devices, CurrentSettingsHolder settings, Func<bool> isOn, IDiagnosticLog log)
    {
        _devices = devices;
        _settings = settings;
        _isOn = isOn;
        _log = log;
    }

    /// <summary>The device to offer a profile to now, as it says its name; null when there is nothing to offer.</summary>
    public string? Device => Current?.Device;

    private Offer? Current =>
        _offer is { } offer && _isOn() && ClientProfileSelector.FindByClientName(_settings.Current.Profiles, offer.Device) is null
            ? offer
            : null;

    /// <summary>Hears of every stream that starts through <paramref name="channel"/>, which notes the device first.</summary>
    public void Follow(TriggerChannelHandler channel)
    {
        ArgumentNullException.ThrowIfNull(channel);
        channel.SessionApplying += (device, _, _) => StreamStarting(device);
    }

    /// <summary>A stream starts, with its device already in the list.</summary>
    public void StreamStarting(string? clientName) =>
        _offer = ProfileOffer.DeviceFor(_settings.Current.Profiles, _devices.Devices, clientName) is { } device ? new Offer(device) : null;

    /// <summary>The person had the offer on screen. Counted once in each stream.</summary>
    public async Task ShownAsync(CancellationToken cancellationToken)
    {
        if (Current is not { Counted: false } offer)
        {
            return;
        }

        offer.Counted = true;
        Write("a profile was offered to the device of this stream, which has none");
        await _devices.CountProfileOfferAsync(offer.Device, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The person said no: this device is not asked about again.</summary>
    public async Task DeclineAsync(CancellationToken cancellationToken)
    {
        if (Current is not { } offer)
        {
            return;
        }

        _offer = null;
        Write("the person wants no profile for the device of this stream: not offered again");
        await _devices.DeclineProfileAsync(offer.Device, cancellationToken).ConfigureAwait(false);
    }

    private void Write(string message) => _log.Write(DiagnosticLevel.Info, "devices", DiagnosticEvents.ProfileOffer, message);

    private sealed class Offer(string device)
    {
        public string Device { get; } = device;

        public bool Counted { get; set; }
    }
}
