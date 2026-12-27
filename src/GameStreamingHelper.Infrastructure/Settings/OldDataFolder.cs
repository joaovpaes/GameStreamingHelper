using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.Infrastructure.Settings;

/// <summary>
/// Takes the data of the app's old name to the folder of the new one, by the rule of <see cref="OldDataHandover"/>. It runs before
/// the app reads any file, with the old app closed. While both names are the same it does nothing.
/// </summary>
public sealed class OldDataFolder(string oldFolder, string newFolder)
{
    // About one second in all: an antivirus or a backup program lets go long before that.
    private const int Attempts = 6;
    private static readonly TimeSpan _retryDelay = TimeSpan.FromMilliseconds(200);

    public async Task<OldDataResult> BringAsync(CancellationToken cancellationToken)
    {
        if (string.Equals(Normalize(oldFolder), Normalize(newFolder), StringComparison.OrdinalIgnoreCase) || !Directory.Exists(oldFolder))
        {
            return OldDataResult.Nothing;
        }

        IReadOnlyCollection<string> oldFiles;
        IReadOnlyCollection<string> newFiles;
        try
        {
            oldFiles = FilesIn(oldFolder);
            newFiles = FilesIn(newFolder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return OldDataResult.Nothing with { Failure = "folder: " + ex.GetType().Name };
        }

        var result = OldDataResult.Nothing with { Left = OldDataHandover.FilesLeft(oldFiles, newFiles).Count };
        foreach (string file in OldDataHandover.FilesToCopy(oldFiles, newFiles))
        {
            string? error = await TryAsync(() => CopyAsync(file, cancellationToken), cancellationToken).ConfigureAwait(false);
            if (error is null)
            {
                result = result with { Copied = result.Copied + 1 };
            }
            else if (OldDataHandover.IsEssential(file))
            {
                return result with { Failure = $"{file}: {error}" };
            }
            else
            {
                result = result with { Skipped = result.Skipped + 1 };
            }
        }

        // After the copy: if that fails, the old version can still put the PC back.
        foreach (string file in OldDataHandover.FilesToMove(oldFiles, newFiles))
        {
            string? error = await TryAsync(() => MoveAsync(file), cancellationToken).ConfigureAwait(false);
            if (error is not null)
            {
                return result with { Failure = $"{file}: {error}" };
            }

            result = result with { Moved = result.Moved + 1 };
        }

        return result;
    }

    /// <summary>Whole or not at all, and on the physical disk before the next one starts: the settings close the copy, so they
    /// may not get there before the others in a power cut.</summary>
    private async Task CopyAsync(string file, CancellationToken cancellationToken)
    {
        string destination = PrepareDestination(file);
        string temp = destination + ".tmp";
        var source = new FileStream(
            Path.Combine(oldFolder, file), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
        await using (source.ConfigureAwait(false))
        {
            var target = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, useAsync: true);
            await using (target.ConfigureAwait(false))
            {
                await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
                await target.FlushAsync(cancellationToken).ConfigureAwait(false);
                target.Flush(flushToDisk: true);
            }
        }

        File.Move(temp, destination, overwrite: true);
    }

    /// <summary>Both folders are side by side on the same disk: a move is a rename, so the record is in one or in the other.</summary>
    private Task MoveAsync(string file)
    {
        File.Move(Path.Combine(oldFolder, file), PrepareDestination(file), overwrite: false);
        return Task.CompletedTask;
    }

    private string PrepareDestination(string file)
    {
        string destination = Path.Combine(newFolder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        return destination;
    }

    /// <summary>Null when it worked; otherwise the kind of the last error. Only a file in use is worth another try.</summary>
    private static async Task<string?> TryAsync(Func<Task> action, CancellationToken cancellationToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await action().ConfigureAwait(false);
                return null;
            }
            catch (IOException) when (attempt < Attempts)
            {
                await Task.Delay(_retryDelay, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return ex.GetType().Name;
            }
        }
    }

    /// <summary>The files of the data folder and of the subfolders the rule looks at, by their path inside it.</summary>
    private static string[] FilesIn(string folder) =>
        [.. new[] { string.Empty, OldDataHandover.BackupsFolder, OldDataHandover.CardsFolder, OldDataHandover.StateFolder }
            .Select(name => Path.Combine(folder, name))
            .Where(Directory.Exists)
            .SelectMany(Directory.EnumerateFiles)
            .Select(path => Path.GetRelativePath(folder, path))];

    private static string Normalize(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
}
