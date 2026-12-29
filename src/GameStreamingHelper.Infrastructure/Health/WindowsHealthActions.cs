using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Infrastructure.CloseGame;
using GameStreamingHelper.Infrastructure.Fps;

namespace GameStreamingHelper.Infrastructure.Health;

/// <summary><see cref="IHealthActions"/> by the ways the app already had.</summary>
public sealed class WindowsHealthActions : IHealthActions
{
    private static readonly TimeSpan _look = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan _limit = TimeSpan.FromSeconds(10);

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
