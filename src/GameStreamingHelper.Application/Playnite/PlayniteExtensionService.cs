using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain;

namespace GameStreamingHelper.Application.Playnite;

/// <summary>Where the Playnite extension stands for the folder the person chose.</summary>
public enum PlayniteExtensionState
{
    /// <summary>No folder given.</summary>
    FolderNotSet,

    /// <summary>The folder is not Playnite's data folder (no <c>config.json</c>, no <c>library</c>).</summary>
    FolderInvalid,

    /// <summary>The extension's files are not next to the app (they come in the zip).</summary>
    SourceMissing,

    /// <summary>Not installed in that Playnite.</summary>
    NotInstalled,

    /// <summary>Installed, same version as the app's copy.</summary>
    Installed,

    /// <summary>Installed, but the app brings another version.</summary>
    Outdated,

    /// <summary>A folder with the extension's name exists but it is not this extension: the app
    /// never touches it.</summary>
    NotOurs,
}

/// <summary>How an install or remove went.</summary>
public enum PlayniteExtensionOutcome
{
    Done,

    /// <summary>Nothing was done because of the state (see <see cref="PlayniteExtensionResult.State"/>).</summary>
    Refused,

    /// <summary>The disk refused (see <see cref="PlayniteExtensionResult.Error"/>).</summary>
    Failed,
}

/// <summary>The outcome and the state afterwards.</summary>
/// <param name="PlayniteOpen">Only after a failure: Playnite is running, and it holds the files of its extensions. Closing its
/// window is not enough, because it can stay in the tray.</param>
public sealed record PlayniteExtensionResult(
    PlayniteExtensionOutcome Outcome, PlayniteExtensionState State, string? Error = null, string? CauseKey = null, bool PlayniteOpen = false);

/// <summary>The few disk operations the service needs, behind an interface so the rules are
/// tested without a disk.</summary>
public interface IPlayniteFiles
{
    bool DirectoryExists(string path);

    bool FileExists(string path);

    /// <summary>The text of a file, or null when it is missing or cannot be read.</summary>
    string? ReadText(string path);

    /// <summary>Makes <paramref name="destination"/> a copy of <paramref name="source"/>, replacing
    /// what was there.</summary>
    void ReplaceDirectory(string source, string destination);

    void DeleteDirectory(string path);

    /// <summary>Playnite is running, in any mode, even without a window.</summary>
    bool IsPlayniteOpen();
}

/// <summary>
/// Installs, updates and removes the Playnite extension in a Playnite folder
/// (docs/adr/0022-nome-do-jogo-pela-extensao-do-playnite.md, section 3). It only ever writes to
/// <c>&lt;folder&gt;\Extensions\GameStreamingHelper.PlayniteBridge</c>, only in a folder that looks like
/// Playnite's data folder, and never in a folder of that name that is not this extension. The extension of the app's
/// old name goes away on the way, by the same rule: the two together would do everything twice (ADR 0071, item 7).
/// </summary>
public sealed class PlayniteExtensionService
{
    /// <summary>The extension's folder name, here and in Playnite's <c>Extensions</c>.</summary>
    public const string FolderName = ProductName.Id + ".PlayniteBridge";

    /// <summary>The <c>Id</c> in the extension's <c>extension.yaml</c>.</summary>
    public const string ExtensionId = ProductName.Id + "_PlayniteBridge";

    private const string OldFolderName = ProductName.OldId + ".PlayniteBridge";
    private const string OldExtensionId = ProductName.OldId + "_PlayniteBridge";

    private const string ManifestName = "extension.yaml";

    private readonly IPlayniteFiles _files;
    private readonly string _sourceFolder;

    /// <param name="files">The disk.</param>
    /// <param name="sourceFolder">The extension's folder as it comes with the app
    /// (<c>playnite-extension\GameStreamingHelper.PlayniteBridge</c> next to the executable).</param>
    public PlayniteExtensionService(IPlayniteFiles files, string sourceFolder)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFolder);

        _files = files;
        _sourceFolder = sourceFolder;
    }

    /// <summary>The usual place of the installed Playnite's data, when it is there; null otherwise
    /// (the portable version can be anywhere: the person picks the folder).</summary>
    public string? SuggestFolder(string appDataPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appDataPath);

        string folder = Path.Combine(appDataPath, "Playnite");
        return LooksLikePlaynite(folder) ? folder : null;
    }

    public PlayniteExtensionState GetState(string? folder)
    {
        string? usable = Check(folder, out PlayniteExtensionState problem);
        if (usable is null)
        {
            return problem;
        }

        string target = TargetOf(usable);
        if (!_files.DirectoryExists(target))
        {
            if (!_files.FileExists(Path.Combine(_sourceFolder, ManifestName)))
            {
                return PlayniteExtensionState.SourceMissing;
            }

            return HasOld(usable) ? PlayniteExtensionState.Outdated : PlayniteExtensionState.NotInstalled;
        }

        string? installed = _files.ReadText(Path.Combine(target, ManifestName));
        if (!string.Equals(ValueOf(installed, "Id"), ExtensionId, StringComparison.Ordinal))
        {
            return PlayniteExtensionState.NotOurs;
        }

        string? bundled = _files.ReadText(Path.Combine(_sourceFolder, ManifestName));
        if (bundled is null)
        {
            return PlayniteExtensionState.SourceMissing;
        }

        return string.Equals(ValueOf(installed, "Version"), ValueOf(bundled, "Version"), StringComparison.Ordinal) && !HasOld(usable)
            ? PlayniteExtensionState.Installed
            : PlayniteExtensionState.Outdated;
    }

    /// <summary>Installs or updates the extension. The one of the old name goes first: with Playnite open it does not go,
    /// and then nothing changed.</summary>
    public PlayniteExtensionResult Install(string? folder)
    {
        PlayniteExtensionState state = GetState(folder);
        if (state is not (PlayniteExtensionState.NotInstalled or PlayniteExtensionState.Installed or PlayniteExtensionState.Outdated))
        {
            return new PlayniteExtensionResult(PlayniteExtensionOutcome.Refused, state);
        }

        try
        {
            string playnite = Check(folder, out _)!;
            RemoveOld(playnite);
            _files.ReplaceDirectory(_sourceFolder, TargetOf(playnite));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Failure(folder, ex);
        }

        return new PlayniteExtensionResult(PlayniteExtensionOutcome.Done, GetState(folder));
    }

    /// <summary>The same for an installed Playnite that never opened: it makes its data folder then, and finds the extension already in it.</summary>
    /// <param name="appDataPath">The roaming application data of the person.</param>
    /// <returns>The folder, to remember; null when it was not done.</returns>
    public (PlayniteExtensionResult Result, string? Folder) InstallBeforeFirstRun(string appDataPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appDataPath);
        string folder = Path.Combine(appDataPath, "Playnite");
        if (LooksLikePlaynite(folder) || _files.DirectoryExists(TargetOf(folder)))
        {
            var usual = Install(folder);
            return (usual, usual.Outcome == PlayniteExtensionOutcome.Done ? folder : null);
        }

        if (!_files.FileExists(Path.Combine(_sourceFolder, ManifestName)))
        {
            return (new PlayniteExtensionResult(PlayniteExtensionOutcome.Refused, PlayniteExtensionState.SourceMissing), null);
        }

        try
        {
            _files.ReplaceDirectory(_sourceFolder, TargetOf(folder));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (Failure(folder, ex), null);
        }

        return (new PlayniteExtensionResult(PlayniteExtensionOutcome.Done, GetState(folder)), folder);
    }

    /// <summary>Removes the extension (only when it is this one), and the one of the old name.</summary>
    public PlayniteExtensionResult Remove(string? folder)
    {
        PlayniteExtensionState state = GetState(folder);
        if (state is not (PlayniteExtensionState.Installed or PlayniteExtensionState.Outdated))
        {
            return new PlayniteExtensionResult(PlayniteExtensionOutcome.Refused, state);
        }

        try
        {
            string playnite = Check(folder, out _)!;
            RemoveOld(playnite);
            if (_files.DirectoryExists(TargetOf(playnite)))
            {
                _files.DeleteDirectory(TargetOf(playnite));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Failure(folder, ex);
        }

        return new PlayniteExtensionResult(PlayniteExtensionOutcome.Done, GetState(folder));
    }

    /// <summary>Playnite open explains a file that Windows does not let go, not a full disk.</summary>
    private PlayniteExtensionResult Failure(string? folder, Exception error)
    {
        string cause = FailureCause.Key(error);
        bool held = cause is FailureCause.Access or FailureCause.File && _files.IsPlayniteOpen();
        return new PlayniteExtensionResult(PlayniteExtensionOutcome.Failed, GetState(folder), error.Message, cause, held);
    }

    private bool HasOld(string folder) =>
        string.Equals(ValueOf(_files.ReadText(Path.Combine(OldTargetOf(folder), ManifestName)), "Id"), OldExtensionId, StringComparison.Ordinal);

    private void RemoveOld(string folder)
    {
        if (HasOld(folder))
        {
            _files.DeleteDirectory(OldTargetOf(folder));
        }
    }

    private static string OldTargetOf(string folder) => Path.Combine(folder, "Extensions", OldFolderName);

    private static string TargetOf(string folder) => Path.Combine(folder, "Extensions", FolderName);

    /// <summary>The trimmed folder when it is usable; otherwise null, with the reason in <paramref name="problem"/>.</summary>
    private string? Check(string? folder, out PlayniteExtensionState problem)
    {
        problem = PlayniteExtensionState.FolderNotSet;
        if (string.IsNullOrWhiteSpace(folder))
        {
            return null;
        }

        string trimmed = folder.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(trimmed) || !LooksLikePlaynite(trimmed))
        {
            problem = PlayniteExtensionState.FolderInvalid;
            return null;
        }

        return trimmed;
    }

    /// <summary>One that never opened has only what <see cref="InstallBeforeFirstRun"/> left in it.</summary>
    private bool LooksLikePlaynite(string folder) =>
        _files.DirectoryExists(folder)
        && (_files.FileExists(Path.Combine(folder, "config.json"))
            || _files.DirectoryExists(Path.Combine(folder, "library"))
            || string.Equals(ValueOf(_files.ReadText(Path.Combine(TargetOf(folder), ManifestName)), "Id"), ExtensionId, StringComparison.Ordinal));

    /// <summary>The value of a top-level <c>Key: value</c> line of the manifest, or null.</summary>
    private static string? ValueOf(string? manifest, string key)
    {
        if (manifest is null)
        {
            return null;
        }

        string prefix = key + ":";
        foreach (string line in manifest.Split('\n'))
        {
            string text = line.Trim();
            if (text.StartsWith(prefix, StringComparison.Ordinal))
            {
                return text[prefix.Length..].Trim().Trim('"', '\'');
            }
        }

        return null;
    }
}
