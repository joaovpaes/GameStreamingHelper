namespace GameStreamingHelper.Domain.Session;

/// <summary>How a limit of FPS falls on the refreshes of the PC's screen.</summary>
public enum FpsPace
{
    /// <summary>It divides the refresh rate: every frame stays for the same number of refreshes.</summary>
    Steady,

    /// <summary>It does not: without a variable refresh rate, some frames stay longer than others.</summary>
    MayStutter,

    /// <summary>More frames than the screen can show.</summary>
    AboveScreen,
}

/// <summary>
/// Which limits of FPS suit the refresh rate of the PC's screen (E55, docs/adr/0024-rtss-unico-limitador-de-fps.md). It only
/// informs: nothing picks a limit by itself. Whether the variable refresh rate is on is not known, and with it on an even pace is
/// still not a promise; and it speaks of the PC's screen, not of the device's.
/// </summary>
public static class FpsPaceRule
{
    private const int LowestLimit = 30;
    private const int MostLimits = 4;

    /// <summary>The refresh rate behind the whole number Windows gives, which cuts 59.94 to 59 and 143.98 to 143. Null when it is not
    /// a rate (0 and 1 mean "the default of the hardware").</summary>
    public static int? ScreenRate(int reported) =>
        reported <= 1 ? null
        : !IsUsualRate(reported) && IsUsualRate(reported + 1) ? reported + 1
        : reported;

    /// <summary>The highest limits that divide the rate, from the lowest up; empty when there is none worth offering.</summary>
    public static IReadOnlyList<int> SteadyLimits(int screenRate)
    {
        var limits = new List<int>(MostLimits);
        for (int parts = 1; limits.Count < MostLimits && screenRate / parts >= LowestLimit; parts++)
        {
            if (screenRate % parts == 0)
            {
                limits.Insert(0, screenRate / parts);
            }
        }

        return limits;
    }

    public static FpsPace Of(int limit, int screenRate) =>
        limit > screenRate ? FpsPace.AboveScreen
        : limit > 0 && screenRate % limit == 0 ? FpsPace.Steady
        : FpsPace.MayStutter;

    // Every rate monitors are sold with is a multiple of 5 or of 12 (60, 75, 144, 165, 240).
    private static bool IsUsualRate(int rate) => rate % 5 == 0 || rate % 12 == 0;
}
