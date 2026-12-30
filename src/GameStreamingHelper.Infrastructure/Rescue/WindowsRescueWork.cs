using System.ComponentModel;
using System.Diagnostics;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Infrastructure.Fps;
using GameStreamingHelper.Infrastructure.Health;
using GameStreamingHelper.Infrastructure.Startup;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Infrastructure.Rescue;

/// <inheritdoc cref="IRescueWork"/>
/// <param name="takeover">Gets the app that is open out of the way.</param>
/// <param name="lockNames">What keeps a single copy of the app open.</param>
/// <param name="putPcBack">Undoes what is on the disk; it is the app that knows how.</param>
/// <param name="app">How the app opens: <see cref="InTheTray"/>.</param>
/// <param name="pipeName">What the app listens on once it is ready; only the tests give another one.</param>
public sealed class WindowsRescueWork(
    AppTakeover takeover,
    IReadOnlyList<string> lockNames,
    Func<IPcBackProgress, CancellationToken, Task> putPcBack,
    ProcessStartInfo app,
    string pipeName = ChannelPipe.Name) : IRescueWork, IDisposable
{
    /// <summary>More than a start of the app takes with nothing left to undo.</summary>
    private static readonly TimeSpan _openLimit = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan _look = TimeSpan.FromMilliseconds(250);

    private InstanceLock? _onlyCopy;

    /// <summary>As Windows opens it at sign-in. Not from its own folder, which could not be updated then (docs/plano/s5-resultado.md).</summary>
    public static ProcessStartInfo InTheTray(string appPath) => Opening(appPath, WindowsStartupRegistration.MinimizedArgument);

    /// <summary>The rescue mode, asked from Playnite's menu.</summary>
    public static ProcessStartInfo FromPlaynite(string appPath) => Opening(appPath, $"{RescueRequest.Flag} {RescueRequest.FromPlayniteFlag}");

    private static ProcessStartInfo Opening(string appPath, string arguments) => new(appPath, arguments)
    {
        UseShellExecute = true,
        WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
    };

    public async Task<AppTakeoverResult> TakeOverAsync(CancellationToken cancellationToken)
    {
        var result = AppTakeoverResult.NotOpen;

        // Twice: Windows may still be closing what has just been ended, or have opened the app in between.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var one = await takeover.RunAsync(cancellationToken).ConfigureAwait(false);
            result = one > result ? one : result;
            _onlyCopy = InstanceLock.TryTake(lockNames, out _);
            if (_onlyCopy is not null || one == AppTakeoverResult.StillOpen)
            {
                return result;
            }

            await Task.Delay(_look, cancellationToken).ConfigureAwait(false);
        }

        return AppTakeoverResult.StillOpen;
    }

    public Task PutPcBackAsync(IPcBackProgress progress, CancellationToken cancellationToken) => putPcBack(progress, cancellationToken);

    public async Task<RescueRtss> OpenRtssAsync(CancellationToken cancellationToken)
    {
        if (RtssInstallLocator.FindInstallDirectory() is null)
        {
            return RescueRtss.NotInstalled;
        }

        if (RtssStartTask.IsRunning())
        {
            return RescueRtss.Open;
        }

        if (!RtssStartTask.CanStart())
        {
            return RescueRtss.Closed;
        }

        return await new WindowsHealthActions().StartRtssAsync(cancellationToken).ConfigureAwait(false) == HealthAnswer.None
            ? RescueRtss.Opened
            : RescueRtss.DidNotOpen;
    }

    public async Task<bool> OpenAppAsync(CancellationToken cancellationToken)
    {
        if (!StartApp())
        {
            return false;
        }

        for (var waited = TimeSpan.Zero; waited < _openLimit; waited += _look)
        {
            // Looked up by name, never opened: opening it would take the place of a Trigger.
            if (Directory.EnumerateFiles(@"\\.\pipe\", pipeName).Any())
            {
                return true;
            }

            await Task.Delay(_look, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>The rescue is closing: a part that did not finish may have kept the app from opening before.</summary>
    public void OpenAppIfLeftClosed()
    {
        if (_onlyCopy is not null)
        {
            _ = StartApp();
        }
    }

    public void Dispose() => _onlyCopy?.Dispose();

    private bool StartApp()
    {
        _onlyCopy?.Dispose();
        _onlyCopy = null;
        try
        {
            using var opened = Process.Start(app);
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}
