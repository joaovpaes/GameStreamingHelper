using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Programs;

namespace GameStreamingHelper.Application.Programs;

/// <summary>
/// Keeps the Trigger and the gate in a folder that no update touches, equal to the ones that came with the app
/// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 2). Never with a stream on. Sunshine is not changed (P5): the person
/// points the commands there. The old Trigger works with this app, so a swap that does not go through can wait.
/// </summary>
/// <param name="programs">The files.</param>
/// <param name="flags">The switch of the feature.</param>
/// <param name="streamOn">Whether there is a stream, or something of one: a session to undo, the gate running.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="log">The log.</param>
/// <param name="installed">The app came from the installer: the switch no longer decides. Its own folder is the updater's, so a Trigger or
/// a gate run from there would end the stream at an update and be missing after an uninstall.</param>
public sealed class FixedProgramsService(
    IFixedPrograms programs,
    IFeatureFlags flags,
    Func<bool> streamOn,
    TimeProvider timeProvider,
    IDiagnosticLog log,
    bool installed = false)
{
    /// <summary>How often the switch and the stream are looked at. The files, only until they are right (P13).</summary>
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(30);

    /// <summary>Then the app gives up until it opens again, or the switch goes off and on.</summary>
    public const int MaxFailedRounds = 5;

    private const string Area = "programs";

    private readonly HashSet<string> _finished = [];
    private readonly HashSet<string> _saidFailed = [];
    private int _failedRounds;

    /// <summary>Raised on any thread, after a program went to the fixed folder.</summary>
    public event Action? Arrived;

    /// <summary>The folder for the commands to paste in Sunshine: the fixed one, once both programs are there.</summary>
    public string CommandsFolder => IsOn && AreThere ? programs.FixedFolder : programs.AppFolder;

    public string FixedFolder => programs.FixedFolder;

    /// <summary>Both programs are in the fixed folder.</summary>
    public bool AreThere => FixedProgramRule.Files.All(programs.IsThere);

    // The card of Sunshine (E52) points its commands there.
    private bool IsOn => installed || flags.IsEnabled(FeatureCatalog.FixedProgramFolderKey) || flags.IsEnabled(FeatureCatalog.SunshineSetupKey);

    public async Task RunAsync(TimeSpan interval, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                try
                {
                    await CheckAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // One bad round must not stop the loop for the rest of the app's life.
                    log.Write(DiagnosticLevel.Error, Area, DiagnosticEvents.FixedProgramFailed, "check failed: " + ex.GetType().Name);
                }

                await Task.Delay(interval, timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The app is shutting down.
        }
    }

    /// <summary>One round over the programs that are not right yet.</summary>
    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        if (!IsOn)
        {
            _finished.Clear();
            _failedRounds = 0;
            _saidFailed.Clear();
            return;
        }

        if (_failedRounds >= MaxFailedRounds)
        {
            return;
        }

        bool failed = false;
        foreach (string file in FixedProgramRule.Files.Where(file => !_finished.Contains(file)))
        {
            // Asked for each one: a stream may start in the middle.
            if (streamOn())
            {
                return;
            }

            if (await BringUpToDateAsync(file, cancellationToken).ConfigureAwait(false))
            {
                _finished.Add(file);
            }
            else
            {
                failed = true;
            }
        }

        _failedRounds = failed ? _failedRounds + 1 : 0;
    }

    /// <summary>True when there is nothing more to do with this one; false to try again in the next round.</summary>
    private async Task<bool> BringUpToDateAsync(string file, CancellationToken cancellationToken)
    {
        try
        {
            var look = programs.Look(file);
            switch (FixedProgramRule.Next(look.Bundled, look.InPlace, look.LastPut))
            {
                case FixedProgramStep.StayGone:
                    log.Write(
                        DiagnosticLevel.Warning,
                        Area,
                        DiagnosticEvents.FixedProgramGone,
                        $"{file} is gone from the fixed folder and is not put back; the antivirus may have quarantined it");
                    return true;

                case FixedProgramStep.Put:
                    return await PutAsync(file, look, cancellationToken).ConfigureAwait(false);

                default:
                    // Also when the app closed right after putting it, before writing it down.
                    if (look.Bundled is { } right && right != look.LastPut)
                    {
                        programs.WriteDown(file, right);
                    }

                    return true;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SayFailed(file, ex.GetType().Name + "; tried again in the next rounds");
            return false;
        }
    }

    private async Task<bool> PutAsync(string file, FixedProgramLook look, CancellationToken cancellationToken)
    {
        string hash = look.Bundled!; // the rule only says "put" for one that came with the app
        var result = await programs.PutAsync(file, hash, cancellationToken).ConfigureAwait(false);
        if (result != FixedProgramPut.Done)
        {
            SayFailed(file, result == FixedProgramPut.Refused ? "refused by the antivirus; not tried again" : "in use; tried again in the next rounds");
            return result == FixedProgramPut.Refused;
        }

        programs.WriteDown(file, hash);
        log.Write(
            DiagnosticLevel.Info,
            Area,
            DiagnosticEvents.FixedProgramPut,
            $"{file} {(look.InPlace is null ? "put in" : "updated in")} the fixed folder");
        Arrived?.Invoke();
        return true;
    }

    // Once for each one: the next rounds would only repeat it. No folder in the log, it carries the Windows user name (P11).
    private void SayFailed(string file, string why)
    {
        if (_saidFailed.Add(file))
        {
            log.Write(DiagnosticLevel.Warning, Area, DiagnosticEvents.FixedProgramFailed, $"{file} did not go to the fixed folder: {why}");
        }
    }
}
