using System.Globalization;
using GameStreamingHelper.Domain.Session;

namespace GameStreamingHelper.App;

/// <summary>The hint under the FPS limit, in the overlay and on the Profiles screen (E55): which limits run evenly on the PC's
/// screen and, when the chosen one is not among them, what to expect of it.</summary>
internal static class FpsHintText
{
    /// <param name="text">The text of a key in the current language.</param>
    /// <param name="screenRate">The refresh rate of the PC's screen; null when it could not be read.</param>
    /// <param name="limit">The chosen limit; null or 0 when there is none.</param>
    /// <returns>Null when there is nothing to say.</returns>
    public static string? For(Func<string, string> text, int? screenRate, int? limit)
    {
        if (screenRate is not { } rate || FpsPaceRule.SteadyLimits(rate) is not { Count: > 0 } steady)
        {
            return null;
        }

        string hint = steady.Count == 1
            ? Fill(text("Fps.Hint.One"), rate, steady[0])
            : Fill(text("Fps.Hint.Many"), rate, string.Join(", ", steady.Take(steady.Count - 1)), steady[^1]);

        return limit is not > 0 ? hint : FpsPaceRule.Of(limit.Value, rate) switch
        {
            FpsPace.MayStutter => hint + " " + Fill(text("Fps.Hint.MayStutter"), limit.Value),
            FpsPace.AboveScreen => hint + " " + Fill(text("Fps.Hint.AboveScreen"), limit.Value),
            _ => hint,
        };
    }

    private static string Fill(string template, params object[] values) => string.Format(CultureInfo.CurrentCulture, template, values);
}
