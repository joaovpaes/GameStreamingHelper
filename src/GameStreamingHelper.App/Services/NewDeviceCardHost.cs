using System.Windows.Threading;
using GameStreamingHelper.Application.Devices;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.App.Services;

/// <summary>
/// Shows the card that offers a profile to a new device (E26) in its own copy of <see cref="CloseGameAlertWindow"/>, from what
/// <see cref="NewDeviceNotice"/> says. The events come on background threads and move to the UI thread. The timer only runs
/// while there is something to offer in this stream.
/// </summary>
internal sealed class NewDeviceCardHost
{
    private readonly NewDeviceNotice _notice;
    private readonly LiveSessionOwner _live;
    private readonly DispatcherTimer _timer = StreamTimer.Every(NewDeviceNotice.CheckInterval);
    private CloseGameAlertWindow? _window;

    /// <summary>Made before the overlay listens to <see cref="AppHost.OverlayRequested"/>: the card leaves before it opens.</summary>
    public NewDeviceCardHost(AppHost host, Dispatcher dispatcher)
        : this(host.CreateNewDeviceNotice(), host.Live)
    {
        void Post(Action action, string what) => host.Fire(dispatcher.InvokeAsync(action).Task, "devices", what);

        host.StreamStarting += (_, profile, _) => Post(() => StreamStarted(profile), "start the card of the new device");
        host.StreamEnded += () => Post(StreamEnded, "end the card of the new device");
        host.OverlayRequested += () => Post(OverlayAsked, "take the card of the new device down");
    }

    /// <summary>Without the app's events: the tests say what happens.</summary>
    internal NewDeviceCardHost(NewDeviceNotice notice, LiveSessionOwner live)
    {
        _notice = notice;
        _live = live;
        _timer.Tick += (_, _) => Step();
    }

    /// <summary>True while the timer runs.</summary>
    internal bool IsWatching => _timer.IsEnabled;

    internal void StreamStarted(ClientProfile profile) => Refresh(() => _notice.StreamStarted(profile));

    internal void StreamEnded() => Refresh(_notice.StreamEnded);

    internal void OverlayAsked() => Refresh(_notice.OverlayAsked);

    internal void Step() => Refresh(() => _notice.Step(_live.Current));

    /// <summary>Closes the window and stops the timer (the app is exiting).</summary>
    public void Close()
    {
        _timer.Stop();
        TakeDown();
    }

    /// <summary>Closed, not hidden: see <see cref="CloseGameAlertWindow"/>.</summary>
    private void TakeDown()
    {
        _window?.Close();
        _window = null;
    }

    private void Refresh(Action change)
    {
        NewDeviceCard? before = _notice.Card;
        change();
        if (_notice.Card != before)
        {
            TakeDown();
            if (_notice.Card is { } card)
            {
                _window = new CloseGameAlertWindow();
                _window.RenderNewDevice(card);
                _window.Open();
            }

            _live.ScreenChanged(LiveScreens.NewDevice, _notice.Card is not null);
        }

        // Only when it changes: setting it again would start the second over.
        if (_timer.IsEnabled != _notice.IsWatching)
        {
            _timer.IsEnabled = _notice.IsWatching;
        }
    }
}
