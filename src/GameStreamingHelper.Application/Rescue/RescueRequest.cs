using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Rescue;

/// <summary><c>GameStreamingHelper.exe --rescue</c>: puts the PC back even with the app stuck (docs/adr/0027-instalacao-completa-e-smart-wizard.md,
/// decision of E13).</summary>
public static class RescueRequest
{
    public const string Flag = SunshineSetupContract.OpenRescue;

    /// <summary>Something could not be done; the lines of the log say what.</summary>
    public const int ExitFailed = 1;

    /// <summary>The person asked for Playnite, and whoever opened the rescue mode opens it.</summary>
    public const int ExitOpenPlaynite = 10;

    /// <summary>Followed by the number of the process of the gate: with it gone, there is no one left to look at the screen.</summary>
    public const string GateFlag = "--gate";

    public static bool IsRequested(IEnumerable<string> args) => args.Contains(Flag, StringComparer.OrdinalIgnoreCase);
}
