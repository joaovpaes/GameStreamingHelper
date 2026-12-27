namespace GameStreamingHelper.Domain.Settings;

/// <summary>
/// What the app takes from the folder of its old name on the first start (docs/adr/0071-nome-game-streaming-helper.md, item 3).
/// Files are named by their path inside the data folder.
/// <para>What the person set up is copied, so the old version still opens with its own. What puts the PC back (P2) is moved,
/// never copied: two apps that both know of a pending session would put the PC back twice.</para>
/// </summary>
public static class OldDataHandover
{
    public const string BackupsFolder = "backups";
    public const string StateFolder = "state";

    /// <summary>The person's own pictures for the cards of the devices; the settings point at them by name.</summary>
    public const string CardsFolder = "cartoes";

    private const string SettingsFile = "settings.json";
    private const string DevicesFile = "devices.json";
    private const string SessionFile = StateFolder + @"\current-session.json";

    // Kept outside the state folder, but they are the same kind of record.
    private const string PlayniteMutedNote = "playnite-audio-muted.json";
    private const string PlayniteDesktopMark = "playnite-desktop-closed.txt";

    /// <summary>The files to copy, in order. The settings go last and close the copy: until they are there it is made again,
    /// from the start. With them there, the new folder is in use and nothing is copied.</summary>
    public static IReadOnlyList<string> FilesToCopy(IReadOnlyCollection<string> oldFiles, IReadOnlyCollection<string> newFiles)
    {
        ArgumentNullException.ThrowIfNull(oldFiles);

        return Has(newFiles, SettingsFile) || !Has(oldFiles, SettingsFile)
            ? []
            : [
                .. oldFiles.Where(IsSettingsBackup).Order(StringComparer.OrdinalIgnoreCase),
                .. oldFiles.Where(IsCardPicture).Order(StringComparer.OrdinalIgnoreCase),
                .. oldFiles.Where(file => Same(file, DevicesFile)),
                .. oldFiles.Where(file => Same(file, SettingsFile)),
            ];
    }

    /// <summary>The records to move, the session first. Each one on its own, whether or not the new folder is in use: a move that
    /// stopped halfway goes on at the next start.</summary>
    public static IReadOnlyList<string> FilesToMove(IReadOnlyCollection<string> oldFiles, IReadOnlyCollection<string> newFiles)
    {
        ArgumentNullException.ThrowIfNull(oldFiles);

        return
        [
            .. oldFiles.Where(file => PutsThePcBack(file) && !Has(newFiles, file))
                .OrderByDescending(file => Same(file, SessionFile))
                .ThenBy(file => file, StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>The records that stay in the old folder because the new app has its own with that name.</summary>
    public static IReadOnlyList<string> FilesLeft(IReadOnlyCollection<string> oldFiles, IReadOnlyCollection<string> newFiles)
    {
        ArgumentNullException.ThrowIfNull(oldFiles);

        return [.. oldFiles.Where(file => PutsThePcBack(file) && Has(newFiles, file))];
    }

    /// <summary>Whether the app stops if this file cannot be copied. A backup is only history, and a card without its picture
    /// shows its icon.</summary>
    public static bool IsEssential(string file) => !IsSettingsBackup(file) && !IsCardPicture(file);

    /// <summary>A record of something to undo on the PC: the session, the frozen game, the programs to close, Playnite's sound.</summary>
    public static bool PutsThePcBack(string file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return Same(file, PlayniteMutedNote)
            || Same(file, PlayniteDesktopMark)
            || (file.StartsWith(StateFolder + @"\", StringComparison.OrdinalIgnoreCase)
                && file.EndsWith(".json", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsSettingsBackup(string file) =>
        file.StartsWith(BackupsFolder + @"\settings-", StringComparison.OrdinalIgnoreCase)
        && file.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

    private static bool IsCardPicture(string file)
    {
        ArgumentNullException.ThrowIfNull(file);

        return file.StartsWith(CardsFolder + @"\", StringComparison.OrdinalIgnoreCase) && !file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Has(IReadOnlyCollection<string> files, string file) => files.Contains(file, StringComparer.OrdinalIgnoreCase);

    private static bool Same(string file, string other) => string.Equals(file, other, StringComparison.OrdinalIgnoreCase);
}
