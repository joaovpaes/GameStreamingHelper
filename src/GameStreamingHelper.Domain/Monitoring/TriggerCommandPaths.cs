using System.Text.RegularExpressions;

namespace GameStreamingHelper.Domain.Monitoring;

/// <summary>
/// Finds where the Sunshine configuration says the Trigger is: the global prep commands in
/// <c>sunshine.conf</c> and the prep commands of each app in <c>apps.json</c>
/// (docs/adr/0061-auxiliar-elevado-separado-do-trigger.md, section 3). Only full paths with a
/// drive letter count: a bare or relative name cannot be checked, and guessing would raise
/// false alarms.
/// </summary>
public static partial class TriggerCommandPaths
{
    public static IReadOnlyList<string> Find(string? sunshineConf, string? appsJson) =>
        [.. SunshineCommands.Read(sunshineConf, appsJson)
            .Where(command => command.Place is SunshineCommandPlace.Do or SunshineCommandPlace.Undo)
            .SelectMany(command => TriggerPath().Matches(command.Text).Select(match => match.Value))
            .Distinct(StringComparer.OrdinalIgnoreCase)];

    // No colon after the drive's own, so a match always starts at the drive letter closest to
    // the name, even in "cmd /c C:\...\GameStreamingHelper.Trigger.exe" with or without quotes.
    [GeneratedRegex(
        @"(?<![A-Za-z])[A-Za-z]:[\\/][^""<>|?*:]*?(?<=[\\/])" + ProductName.Id + @"\.Trigger\.exe(?![\w.])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TriggerPath();
}
