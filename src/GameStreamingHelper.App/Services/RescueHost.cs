using System.Diagnostics;
using System.Windows.Interop;
using System.Windows.Threading;
using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Infrastructure.Overlay;

namespace GameStreamingHelper.App.Services;

/// <summary>Opens the screen of the rescue mode, reads the controller for it and does what the person chooses, until they leave. Of the UI
/// thread.</summary>
internal sealed class RescueHost : IDisposable
{
    /// <summary>For what was asked before leaving. The report takes a few seconds; a program, up to 10.</summary>
    private static readonly TimeSpan _finishLimit = TimeSpan.FromSeconds(15);

    private readonly RescueScreen _screen;
    private readonly RescueWindow _window;
    private readonly IDiagnosticLog _log;
    private readonly GamepadPoller _controllers;
    private readonly GamepadNavigator _navigator = new();
    private readonly DispatcherTimer _timer = StreamTimer.Every(TimeSpan.FromMilliseconds(16));
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly TaskCompletionSource<RescueAction> _choice = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Windows takes 5 s to say that a program does not answer, and one of the list may close by itself.</summary>
    private readonly DispatcherTimer _look = StreamTimer.Every(TimeSpan.FromSeconds(2));
    private IStuckPrograms? _programs;
    private Func<Task>? _report;
    private Task _work = Task.CompletedTask;
    private bool _isLooking;

    public RescueHost(bool isStreamWaiting, IGamepadReader controllers, IDiagnosticLog log)
    {
        _screen = new RescueScreen(isStreamWaiting);
        _window = new RescueWindow(_screen);
        _log = log;
        _controllers = new GamepadPoller(controllers);
        _window.Chosen += Choose;
        _window.Closed += (_, _) => Leave();
        _timer.Tick += (_, _) => ReadControllers();
        _look.Tick += (_, _) => Look();
    }

    /// <summary>How the person left; <see cref="RescueAction.Leave"/> when there is no one to choose any more.</summary>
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

    /// <summary>The PC is back, as far as it goes: from now on there is more to ask for.</summary>
    /// <param name="programs">What can be closed.</param>
    /// <param name="report">Writes the diagnostic package.</param>
    public void Offer(IStuckPrograms programs, Func<Task> report)
    {
        _programs = programs;
        _report = report;
        if (!_choice.Task.IsCompleted)
        {
            _look.Start();
            Look();
        }
    }

    /// <summary>The program must not end in the middle of what was asked of it.</summary>
    public async Task FinishAsync()
    {
        try
        {
            await _work.WaitAsync(_finishLimit);
        }
        catch (TimeoutException)
        {
            _log.Write(DiagnosticLevel.Warning, "rescue", DiagnosticEvents.RescueFailed, "left before the last request was over");
        }
    }

    /// <summary>The window was closed, or the stream is gone: the work goes on to its end with no one looking.</summary>
    public void Leave()
    {
        StopReading();
        _window.Hide();
        _choice.TrySetResult(RescueAction.Leave);
    }

    public void Dispose()
    {
        StopReading();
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

    internal Task LookAsync() => _programs is { } programs && !_isLooking ? LookAsync(programs) : Task.CompletedTask;

    private void Look() => LookAsync().Observe(_log, "rescue", "look for stuck programs");

    /// <summary>Away from the UI thread: it reads every program with a window.</summary>
    private async Task LookAsync(IStuckPrograms programs)
    {
        _isLooking = true;
        try
        {
            var found = await Task.Run(() => programs.FindAsync(CancellationToken.None));

            // Only then: a button that is drawn again loses the click that had begun on it.
            if (_screen.Show(found))
            {
                _window.Render();
            }
        }
        finally
        {
            _isLooking = false;
        }
    }

    private void Choose(RescueChoice choice)
    {
        _log.Write(DiagnosticLevel.Info, "rescue", DiagnosticEvents.Rescue, "the person chose " + choice.Action);
        if (choice.Action == RescueAction.CloseProgram && _programs is { } programs && choice.Program is { } program)
        {
            string title = program.Window.Title;
            _work = DoAsync(
                new RescueNews(RescueNewsKind.Closing, title),
                async () => RescueNews.OfClosing(await programs.CloseAsync(program, CancellationToken.None), title),
                new RescueNews(RescueNewsKind.NotClosed, title));
        }
        else if (choice.Action == RescueAction.Report && _report is { } report)
        {
            _work = DoAsync(
                new RescueNews(RescueNewsKind.Reporting),
                async () =>
                {
                    await report();
                    return new RescueNews(RescueNewsKind.Reported);
                },
                new RescueNews(RescueNewsKind.NotReported));
        }
        else if (choice.Action is RescueAction.OpenPlaynite or RescueAction.Leave)
        {
            StopReading();
            _choice.TrySetResult(choice.Action);
        }
    }

    /// <summary>Never throws: a click started it.</summary>
    private async Task DoAsync(RescueNews busy, Func<Task<RescueNews>> work, RescueNews failed)
    {
        Tell(busy);
        RescueNews news;
        try
        {
            news = await Task.Run(work);
        }
        catch (Exception ex)
        {
            _log.Write(DiagnosticLevel.Warning, "rescue", DiagnosticEvents.RescueFailed, busy.Kind + " failed: " + ex.GetType().Name);
            news = failed;
        }

        Tell(news);
        Look();
        if (!_choice.Task.IsCompleted)
        {
            // What was closed may have had it.
            TakeFront();
        }
    }

    private void Tell(RescueNews news)
    {
        _screen.Show(news);
        _window.Render();
    }

    private void StopReading()
    {
        _timer.Stop();
        _look.Stop();
    }

    private void TakeFront() => WindowsForegroundFocus.FocusAsync(new WindowInteropHelper(_window).Handle).Observe(_log, "rescue", "take the front");
}
