using System.Diagnostics;
using System.Windows.Interop;
using System.Windows.Threading;
using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Infrastructure.Overlay;

namespace GameStreamingHelper.App.Services;

/// <summary>Opens the screen of the rescue mode, reads the controller for it and waits for what the person chooses. Of the UI thread.</summary>
internal sealed class RescueHost : IDisposable
{
    private readonly RescueScreen _screen;
    private readonly RescueWindow _window;
    private readonly IDiagnosticLog _log;
    private readonly GamepadPoller _controllers;
    private readonly GamepadNavigator _navigator = new();
    private readonly DispatcherTimer _timer = StreamTimer.Every(TimeSpan.FromMilliseconds(16));
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly TaskCompletionSource<RescueAction> _choice = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public RescueHost(bool isStreamWaiting, IGamepadReader controllers, IDiagnosticLog log)
    {
        _screen = new RescueScreen(isStreamWaiting);
        _window = new RescueWindow(_screen);
        _log = log;
        _controllers = new GamepadPoller(controllers);
        _window.Chosen += Choose;
        _window.Closed += (_, _) => Leave();
        _timer.Tick += (_, _) => ReadControllers();
    }

    /// <summary>What the person chose; <see cref="RescueAction.Leave"/> when there is no one to choose any more.</summary>
    public Task<RescueAction> Choice => _choice.Task;

    internal RescueWindow Window => _window;

    public void Open()
    {
        _window.Fit();
        _window.Show();
        _navigator.Reset(_controllers.Read(_clock.Elapsed));
        _timer.Start();
        TakeFront();
    }

    public void Show(RescueLine line)
    {
        _screen.Show(line);
        _window.Render();
        if (!_screen.IsWorking)
        {
            // The game that was let go, or the screen that changed, may have taken it.
            TakeFront();
        }
    }

    /// <summary>The window was closed, or the stream is gone: the work goes on to its end with no one looking.</summary>
    public void Leave()
    {
        _timer.Stop();
        _window.Hide();
        _choice.TrySetResult(RescueAction.Leave);
    }

    public void Dispose()
    {
        _timer.Stop();
        _window.Close();
    }

    internal void ReadControllers()
    {
        var now = _clock.Elapsed;
        foreach (var input in _navigator.Update(_controllers.Read(now), now))
        {
            _window.Press(input);
        }
    }

    private void Choose(RescueAction action)
    {
        _log.Write(DiagnosticLevel.Info, "rescue", DiagnosticEvents.Rescue, "the person chose " + action);
        _timer.Stop();
        _choice.TrySetResult(action);
    }

    private void TakeFront() => WindowsForegroundFocus.FocusAsync(new WindowInteropHelper(_window).Handle).Observe(_log, "rescue", "take the front");
}
