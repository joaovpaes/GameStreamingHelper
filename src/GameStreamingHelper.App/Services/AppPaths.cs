using System.IO;
using GameStreamingHelper.Domain.Programs;

namespace GameStreamingHelper.App.Services;

/// <summary>Where the files of one host live: the user's own folders, or a test folder.</summary>
internal sealed record AppPaths(string Settings, string Snapshot, string Paused, string Devices)
{
    /// <summary>The stores' programs the app opened and still has to close (E24).</summary>
    public string LaunchersToClose => Path.Combine(FolderOf(Paused), "launchers-to-close.json");

    /// <summary>The way back of the assistant's screen trial (E5g).</summary>
    public string ScreenTrial => Path.Combine(FolderOf(Snapshot), "screen-trial.json");

    /// <summary>Next to the settings, so a test's host never touches the person's folder (E4a).</summary>
    public string FixedPrograms => Path.Combine(FolderOf(Settings), FixedProgramRule.FolderName);

    /// <summary>The covers of the games, made again when they are missing.</summary>
    public string Covers => Path.Combine(FolderOf(Settings), "cache", "capas");

    private static string FolderOf(string file) => Path.GetDirectoryName(file) ?? string.Empty;
}
