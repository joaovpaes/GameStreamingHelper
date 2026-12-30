using System.Globalization;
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

    /// <summary>Asked from Playnite's menu: the person is in it, so it stays open.</summary>
    public const string FromPlayniteFlag = "--from-playnite";

    /// <summary>Puts the PC back and closes, for the tests on the CI: no one is there to choose.</summary>
    public const string NoScreenFlag = "--no-screen";

    public static bool IsRequested(IEnumerable<string> args) => args.Contains(Flag, StringComparer.OrdinalIgnoreCase);

    public static bool HasScreen(IEnumerable<string> args) => !args.Contains(NoScreenFlag, StringComparer.OrdinalIgnoreCase);

    public static bool IsFromPlaynite(IEnumerable<string> args) => args.Contains(FromPlayniteFlag, StringComparer.OrdinalIgnoreCase);

    /// <summary>The number of the process of the gate that opened it; null when it was not the gate.</summary>
    public static int? GateOf(IReadOnlyList<string> args)
    {
        for (int i = 0; i + 1 < args.Count; i++)
        {
            if (args[i].Equals(GateFlag, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int id)
                && id > 0)
            {
                return id;
            }
        }

        return null;
    }
}
