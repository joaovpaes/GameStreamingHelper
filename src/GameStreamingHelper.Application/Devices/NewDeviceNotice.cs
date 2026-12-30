using System.Globalization;
using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Application.Transitions;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.Application.Devices;

/// <param name="Device">The device, as it says its name.</param>
/// <param name="Combo">What opens the overlay in this stream.</param>
/// <param name="HoldMs">For how long it is held.</param>
public sealed record NewDeviceCard(string Device, GamepadButtons Combo, int HoldMs);

/// <summary>
/// When the card that offers a profile to a new device is on screen (E26, addendum E26 of
/// docs/adr/0023-salvar-no-perfil-pelo-overlay.md): once in each stream, for <see cref="Limit"/>, with Playnite in sight, a
/// controller there and nothing else of the app over it. Opening the overlay ends it: the question is already there.
/// </summary>
/// <remarks>The caller runs <see cref="Step"/> about every <see cref="CheckInterval"/> while <see cref="IsWatching"/>, and not
/// at all otherwise: a stream with nothing to offer costs nothing. Not thread-safe: every call comes from the UI's thread.</remarks>
/// <param name="offer">Who gets the offer, and how many times.</param>
/// <param name="reader">The controllers: with none, nobody could answer.</param>
/// <param name="settings">The combo that opens the overlay.</param>
/// <param name="gameIsOpen">Playnite's own file, for a stream in which nobody else asked it (a profile without the curtain).</param>
/// <param name="time">The clock.</param>
/// <param name="log">Where the end of the card is told, never with the device's name (P11).</param>
public sealed class NewDeviceNotice(
    NewDeviceOffer offer, IGamepadReader reader, CurrentSettingsHolder settings, Func<bool> gameIsOpen, TimeProvider time, IDiagnosticLog log)
{
    /// <summary>How long the card stays.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    /// <summary>How often <see cref="Step"/> runs while there is something to offer.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    private ClientProfile? _profile;
    private long _shownAt;

    /// <summary>True while the card may still show, or is on screen.</summary>
    public bool IsWatching { get; private set; }

    /// <summary>What is on screen now; null for nothing.</summary>
    public NewDeviceCard? Card { get; private set; }

    /// <summary>A stream starts, or comes back from a pause.</summary>
    /// <param name="profile">The profile it uses: it may have a combo of its own.</param>
    public void StreamStarted(ClientProfile profile)
    {
        _profile = profile;
        Card = null;
        IsWatching = offer.Device is not null;
    }

    public void StreamEnded() => Finish("the stream ended");

    /// <summary>The overlay is about to open, with the question.</summary>
    public void OverlayAsked() => Finish("the overlay was asked for");

    /// <summary>One look at what is on screen.</summary>
    public void Step(LiveSession live)
    {
        ArgumentNullException.ThrowIfNull(live);
        if (!IsWatching)
        {
            return;
        }

        if (offer.Device is not { } device)
        {
            Finish("there is nothing to offer any more");
        }
        else if (Card is not null)
        {
            if (time.GetElapsedTime(_shownAt) >= Limit)
            {
                Finish("its time was over");
            }
            else if (!PlayniteInSight(live))
            {
                Finish("something else came to the screen");
            }
        }
        else if (live.Screens.HasFlag(LiveScreens.Overlay))
        {
            Finish("the overlay is open");
        }
        else if (live.ProfileApplied() && PlayniteInSight(live) && settings.Current.Controller is { Overlay.Enabled: true } controller && HasController())
        {
            if (live.Game.FollowedByPlaynite is null && gameIsOpen())
            {
                // Nobody would tell when it closes, and this file is not to be read every second during a game.
                Finish("a game is already open");
                return;
            }

            ComboSettings combo = controller.OverlayCombo(_profile);
            Card = new NewDeviceCard(device, combo.ToMask(), combo.HoldMs);
            _shownAt = time.GetTimestamp();
            offer.ShownAsync(CancellationToken.None).Observe(log, "devices", "count the offer of a profile");
        }
    }

    /// <summary>No game, no Windows desktop, and nothing else of the app on the screen.</summary>
    private static bool PlayniteInSight(LiveSession live) =>
        (live.Screens & ~LiveScreens.NewDevice) == LiveScreens.None
        && live is { Ending: null, Desktop: false }
        && live.Game.FollowedByPlaynite != true
        && live.WatchedGame() is null;

    private bool HasController()
    {
        for (int slot = 0; slot < ComboDetector.MaxControllers; slot++)
        {
            if (reader.Read(slot).Connected)
            {
                return true;
            }
        }

        return false;
    }

    private void Finish(string why)
    {
        if (IsWatching)
        {
            string card = Card is null
                ? "the card of the new device was not shown"
                : string.Create(CultureInfo.InvariantCulture, $"the card of the new device left after {time.GetElapsedTime(_shownAt).TotalMilliseconds:0} ms");
            log.Write(DiagnosticLevel.Info, "devices", DiagnosticEvents.ProfileOffer, card + ": " + why);
        }

        IsWatching = false;
        Card = null;
    }
}
