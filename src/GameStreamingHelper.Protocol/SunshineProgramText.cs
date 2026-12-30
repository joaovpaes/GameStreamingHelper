using System.Text.RegularExpressions;

namespace GameStreamingHelper.Protocol;

/// <summary>The Trigger and the gate inside a command of Sunshine, by the name of today or by the old one (ADR 0071).</summary>
internal static partial class SunshineProgramText
{
    public const string Trigger = "Trigger";
    public const string Gate = "LaunchWait";

    /// <summary>Whether the command runs this program, wherever it is.</summary>
    public static bool Runs(string? command, string program) =>
        command is not null && OurProgram().Matches(command).Any(match => IsProgram(match, program));

    /// <summary>The command is the Trigger and nothing else: <c>"…\GameStreamingHelper.Trigger.exe" start</c>.</summary>
    public static bool IsOnlyTheTrigger(string command)
    {
        string text = command.Trim();
        var match = OurProgram().Match(text);
        return match is { Success: true, Index: 0 }
            && IsProgram(match, Trigger)
            && !RunsSomethingBefore(match.Value)
            && text[match.Length..].Trim() is "start" or "end";
    }

    /// <summary>The same command with the Trigger and the gate of <paramref name="folder"/>. One already there stays as it is written.</summary>
    public static string PointTo(string command, string folder) =>
        OurProgram().Replace(command, match =>
        {
            string program = PathOf(folder, IsProgram(match, Trigger) ? Trigger : Gate);
            string written = match.Value.Trim('"').Replace('/', '\\');
            return RunsSomethingBefore(match.Value) || string.Equals(written, program, StringComparison.OrdinalIgnoreCase) ? match.Value : $"\"{program}\"";
        });

    /// <summary>The Do or the Undo of a new preparation.</summary>
    public static string TriggerCommand(string folder, string verb) => $"\"{PathOf(folder, Trigger)}\" {verb}";

    /// <summary>Whether an application with this command opens Playnite in full screen, by the gate or not.</summary>
    public static bool OpensPlaynite(string? command) =>
        command is not null && ((Runs(command, Gate) && !OpensRescue(command)) || Playnite().IsMatch(command));

    /// <summary>Whether an application with this command opens the rescue mode, by the gate of any folder.</summary>
    public static bool OpensRescue(string? command) =>
        command is not null
        && OurProgram().Matches(command).Any(match =>
            IsProgram(match, Gate) && command[(match.Index + match.Length)..].Trim().Equals(SunshineSetupContract.OpenRescue, StringComparison.OrdinalIgnoreCase));

    /// <summary>The same command run by the gate of <paramref name="folder"/>; null when it is not the full-screen Playnite, with its full path
    /// and nothing before it.</summary>
    public static string? ByTheGate(string command, string folder) =>
        PathOfPlaynite(command) is { } path ? $"\"{PathOf(folder, Gate)}\" \"{path}\"{PlayniteItself().Match(command).Groups["rest"].Value}" : null;

    /// <summary>The Playnite a command opens by itself; null for any other command.</summary>
    public static string? PathOfPlaynite(string? command) =>
        PlayniteItself().Match(command ?? string.Empty) is { Success: true } match && !RunsSomethingBefore(match.Groups["path"].Value)
            ? match.Groups["path"].Value
            : null;

    /// <summary>The command of an application that opens the Playnite the gate finds.</summary>
    public static string PlayniteCommand(string folder) => $"\"{PathOf(folder, Gate)}\" {SunshineSetupContract.OpenPlaynite}";

    /// <summary>The command of the application that opens the rescue mode.</summary>
    public static string RescueCommand(string folder) => $"\"{PathOf(folder, Gate)}\" {SunshineSetupContract.OpenRescue}";

    /// <summary>One of the commands runs the Trigger or the gate from a full path, and it is not there.</summary>
    public static bool AnyGone(IEnumerable<string?> commands, Func<string, bool> isGone) =>
        commands.OfType<string>()
            .SelectMany(command => OurProgram().Matches(command))
            .Select(match => match.Value.Trim('"'))
            .Any(path => path is [_, ':', ..] && isGone(path));

    private static string PathOf(string folder, string program) =>
        $"{folder.TrimEnd('\\', '/')}\\{ElevatedCloseContract.InstallFolderName}.{program}.exe";

    private static bool IsProgram(Match match, string program) =>
        string.Equals(match.Groups["program"].Value, program, StringComparison.OrdinalIgnoreCase);

    // "C:\tools\wait.exe ..\x\GameStreamingHelper.Trigger.exe": without quotes it could be read as one path, and changing it would lose the first program.
    private static bool RunsSomethingBefore(string path) => AnotherProgram().IsMatch(path);

    // Its folder, full or relative, and the quotes around it when it has them. No colon after the drive's own, so the match starts at the
    // drive letter closest to the name.
    private const string Program =
        @"(?:(?<![\w.])[A-Za-z]:[\\/](?:[^""<>|?*:]*[\\/])?|(?<![^\s""])[^\s""<>|?*:]*[\\/]|(?<![\w.\\/]))(?:"
        + ElevatedCloseContract.InstallFolderName + "|" + ElevatedCloseContract.OldInstallFolderName
        + @")\.(?<program>" + Trigger + "|" + Gate + @")\.exe(?![\w.])";

    [GeneratedRegex("\"" + Program + "\"|" + Program, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OurProgram();

    [GeneratedRegex(@"\.(?:exe|com|bat|cmd)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AnotherProgram();

    [GeneratedRegex(
        @"(?<![\w.])Playnite\.(?:FullscreenApp\.exe(?![\w.])|DesktopApp\.exe\b.*--startfullscreen\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Playnite();

    // From the drive to the name, and no variable of Sunshine in it.
    private const string PlaynitePath = @"(?<path>[A-Za-z]:[\\/](?:[^""<>|?*:$]*[\\/])?Playnite\.FullscreenApp\.exe)";

    [GeneratedRegex(
        "^\\s*(?:\"" + PlaynitePath + "\"|" + PlaynitePath + ")(?<rest>|\\s.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex PlayniteItself();
}
