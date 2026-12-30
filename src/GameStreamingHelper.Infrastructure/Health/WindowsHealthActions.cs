using System.ComponentModel;
using System.Diagnostics;
using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Infrastructure.CloseGame;
using GameStreamingHelper.Infrastructure.Fps;
using GameStreamingHelper.Infrastructure.Launcher;

namespace GameStreamingHelper.Infrastructure.Health;

/// <summary><see cref="IHealthActions"/> by the ways the app already had.</summary>
/// <param name="findPlaynite">The program of the full screen; only the tests give another one.</param>
public sealed class WindowsHealthActions(Func<string?>? findPlaynite = null) : IHealthActions
{
    private const string DesktopPlaynite = WindowsPlayniteRestartProbe.DesktopProcessName + ".exe";

    private static readonly TimeSpan _look = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(10);

    private readonly Func<string?> _findPlaynite = findPlaynite ?? (() => WindowsPlayniteLocator.ForThisPerson().Find());

    public HealthAnswer OpenPlaynite(bool fullScreen)
    {
        if (_findPlaynite() is not { } program)
        {
            return HealthAnswer.Failed;
        }

        string folder = Path.GetDirectoryName(program)!;
        try
        {
            using var opened = Process.Start(new ProcessStartInfo(fullScreen ? program : Path.Combine(folder, DesktopPlaynite))
            {
                UseShellExecute = true,
                WorkingDirectory = folder,
            });
            return HealthAnswer.PlayniteOpened;
        }
        catch (Win32Exception)
        {
            return HealthAnswer.Failed;
        }
    }

    public async Task<HealthAnswer> StartRtssAsync(CancellationToken cancellationToken)
    {
        if (!RtssStartTask.Start())
        {
            return HealthAnswer.RtssDidNotOpen;
        }

        for (var waited = TimeSpan.Zero; waited < _limit; waited += _look)
        {
            if (RtssStartTask.IsRunning())
            {
                return HealthAnswer.None;
            }

            await Task.Delay(_look, cancellationToken).ConfigureAwait(false);
        }

        return HealthAnswer.RtssDidNotOpen;
    }

    public Task<HealthAnswer> AllowRtssAsync(CancellationToken cancellationToken) => Task.FromResult(RtssProfileAccess.RequestGrant().Outcome switch
    {
        RtssGrantOutcome.Granted => HealthAnswer.None,
        RtssGrantOutcome.Cancelled => HealthAnswer.NotAllowed,
        _ => HealthAnswer.Failed,
    });

    public async Task<HealthAnswer> AllowAdministratorAsync(CancellationToken cancellationToken) =>
        (await new WindowsElevatedCloseSetup().InstallAsync(cancellationToken).ConfigureAwait(false)).Outcome switch
        {
            ElevatedCloseSetupOutcome.Done => HealthAnswer.None,
            ElevatedCloseSetupOutcome.Canceled => HealthAnswer.NotAllowed,
            _ => HealthAnswer.Failed,
        };
}
