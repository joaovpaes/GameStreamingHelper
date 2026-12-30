using GameStreamingHelper.Application.Diagnostics;

namespace GameStreamingHelper.Application.Rescue;

public enum RescueOpening
{
    Opened,

    /// <summary>Windows did not let it out of the group of the stream: Sunshine ends it together with the stream.</summary>
    OpenedInTheStream,
    AppNotFound,
    DidNotOpen,
}

/// <summary>The rescue mode seen by the gate: another program, which may be of another version.</summary>
public interface IRescueProgram
{
    RescueOpening Open();

    /// <summary>Waits until it closes. Its exit code.</summary>
    Task<int> WaitAsync(CancellationToken cancellationToken);

    /// <summary>Tells the app that the stream begins, as Sunshine does with the other applications, and waits for the profile. False when
    /// it could not be asked.</summary>
    Task<bool> TellStreamStartedAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The gate of the application "Resgate" of Sunshine (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E13): the stream lasts
/// as long as the rescue mode. The profile of the device is only asked for when the person goes on to Playnite: on the way in, the app that
/// would apply it may be the one that is stuck.
/// </summary>
public sealed class RescueGate(IRescueProgram rescue, IDiagnosticLog log)
{
    private const string Area = "launchWait";

    /// <returns>Whether the person asked for Playnite, and the stream goes on with it.</returns>
    public async Task<bool> RunAsync(CancellationToken cancellationToken)
    {
        var opening = rescue.Open();
        if (opening is RescueOpening.AppNotFound or RescueOpening.DidNotOpen)
        {
            log.Write(DiagnosticLevel.Error, Area, DiagnosticEvents.RescueFailed, $"ending: the rescue mode did not open ({opening})");
            return false;
        }

        log.Write(
            opening == RescueOpening.Opened ? DiagnosticLevel.Info : DiagnosticLevel.Warning,
            Area,
            DiagnosticEvents.Rescue,
            $"the rescue mode is open ({opening})");
        if (await rescue.WaitAsync(cancellationToken).ConfigureAwait(false) != RescueRequest.ExitOpenPlaynite)
        {
            log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.Rescue, "ending: the rescue mode closed");
            return false;
        }

        bool told = await rescue.TellStreamStartedAsync(cancellationToken).ConfigureAwait(false);
        log.Write(
            told ? DiagnosticLevel.Info : DiagnosticLevel.Warning,
            Area,
            told ? DiagnosticEvents.Rescue : DiagnosticEvents.RescueFailed,
            told ? "going on to Playnite" : "going on to Playnite, without the profile of the device");
        return true;
    }
}
