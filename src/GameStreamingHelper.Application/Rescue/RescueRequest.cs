using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Rescue;

/// <summary><c>GameStreamingHelper.exe --rescue</c>: puts the PC back even with the app stuck (docs/adr/0027-instalacao-completa-e-smart-wizard.md,
/// decision of E13).</summary>
public static class RescueRequest
{
    public const string Flag = SunshineSetupContract.OpenRescue;

    /// <summary>Something could not be done; the lines of the log say what.</summary>
    public const int ExitFailed = 1;

    public static bool IsRequested(IEnumerable<string> args) => args.Contains(Flag, StringComparer.OrdinalIgnoreCase);
}
