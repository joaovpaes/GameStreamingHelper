using System.Text.RegularExpressions;

namespace GameStreamingHelper.Domain.Monitoring;

/// <summary>
/// The commands of Sunshine that still call the app by its old name (docs/adr/0071-nome-game-streaming-helper.md, item 8). The
/// old Trigger does not find the app with the new name, and the stream starts without the profile, with no error. The app does
/// not change Sunshine (P5): it gives back each command rewritten, ready to paste.
/// </summary>
public static partial class OldSunshineCommands
{
    /// <param name="sunshineConf">The text of <c>sunshine.conf</c>; null when it could not be read.</param>
    /// <param name="appsJson">The text of <c>apps.json</c>; null when it could not be read.</param>
    /// <param name="appFolder">Where the app with the new name is.</param>
    /// <param name="helpersFolder">Where Sunshine should run the Trigger and the gate from (ADR 0028); null when next to the app.</param>
    /// <returns>Only the commands to change, each where it is written and with the new text. The rest of the command stays.</returns>
    public static IReadOnlyList<SunshineCommand> Find(string? sunshineConf, string? appsJson, string appFolder, string? helpersFolder = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appFolder);

        return [.. SunshineCommands.Read(sunshineConf, appsJson)
            .Where(command => OldProgram().IsMatch(command.Text))
            .Select(command => command with { Text = OldProgram().Replace(command.Text, match => NewProgram(match, appFolder, helpersFolder ?? appFolder)) })
            .Distinct()];
    }

    // Always between quotes: the folder may have a space. Always a Windows path, also where the tests run on Linux (no Path here).
    private static string NewProgram(Match match, string appFolder, string helpersFolder)
    {
        string program = ProgramOf(match);
        string folder = program == ProductName.Id ? appFolder : helpersFolder;
        return $"\"{folder.TrimEnd('\\', '/')}\\{program}.exe\"";
    }

    private static string ProgramOf(Match match) => match.Groups["program"].Value.ToUpperInvariant() switch
    {
        ".TRIGGER" => ProductName.TriggerProgram,
        ".LAUNCHWAIT" => ProductName.LaunchWaitProgram,
        _ => ProductName.Id,
    };

    // The app itself too: the guide has a command that opens it when the stream starts.
    // With its folder, full or relative, and the quotes around it when it has them. As in TriggerCommandPaths, no colon after the
    // drive's own, so the match starts at the drive letter closest to the name.
    private const string Program =
        @"(?:(?<![\w.])[A-Za-z]:[\\/](?:[^""<>|?*:]*[\\/])?|(?<![^\s""])[^\s""<>|?*:]*[\\/]|(?<![\w.\\/]))"
        + ProductName.OldId + @"(?<program>\.Trigger|\.LaunchWait)?\.exe(?![\w.])";

    [GeneratedRegex("\"" + Program + "\"|" + Program, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OldProgram();
}
