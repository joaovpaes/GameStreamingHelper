using System.Security.Cryptography;
using GameStreamingHelper.Application.Programs;

namespace GameStreamingHelper.Infrastructure.Programs;

/// <inheritdoc cref="IFixedPrograms"/>
/// <param name="appFolder">Where the app is.</param>
/// <param name="fixedFolder">Where Sunshine runs the programs from.</param>
/// <param name="retryDelay">Between one try and the next; only a test changes it.</param>
public sealed class FixedProgramFiles(string appFolder, string fixedFolder, TimeSpan? retryDelay = null) : IFixedPrograms
{
    // S5: 20 of 200 swaps failed at the first try, with nothing running.
    private const int Attempts = 3;

    // ERROR_VIRUS_INFECTED and ERROR_VIRUS_DELETED, as an HRESULT.
    private const int VirusInfected = unchecked((int)0x800700E1);
    private const int VirusDeleted = unchecked((int)0x800700E2);

    private readonly TimeSpan _retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(200);

    public string AppFolder => appFolder;

    public string FixedFolder => fixedFolder;

    public bool IsThere(string file) => File.Exists(Path.Combine(fixedFolder, file));

    public FixedProgramLook Look(string file) =>
        new(HashOf(Path.Combine(appFolder, file)), HashOf(Path.Combine(fixedFolder, file)), ReadNote(file));

    public async Task<FixedProgramPut> PutAsync(string file, string hash, CancellationToken cancellationToken)
    {
        string temp = Path.Combine(fixedFolder, file + ".new");
        try
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(fixedFolder);
                    CopyWhole(Path.Combine(appFolder, file), temp, hash);
                    File.Move(temp, Path.Combine(fixedFolder, file), overwrite: true);
                    return FixedProgramPut.Done;
                }
                catch (IOException ex) when (ex.HResult is VirusInfected or VirusDeleted)
                {
                    return FixedProgramPut.Refused;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // A running program is an access denied.
                    if (attempt == Attempts)
                    {
                        return FixedProgramPut.Busy;
                    }
                }

                await Task.Delay(_retryDelay, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            TryDelete(temp);
        }
    }

    public void WriteDown(string file, string hash) => File.WriteAllText(NoteOf(file), hash);

    /// <summary>On the physical disk before the swap: a power cut must not leave Sunshine with an empty Trigger.</summary>
    private static void CopyWhole(string source, string temp, string hash)
    {
        File.Copy(source, temp, overwrite: true);
        File.SetAttributes(temp, FileAttributes.Normal);
        using var copy = new FileStream(temp, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        if (Convert.ToHexString(SHA256.HashData(copy)) != hash)
        {
            throw new IOException("the copy is not the file that was looked at");
        }

        copy.Flush(flushToDisk: true);
    }

    private static string? HashOf(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private string NoteOf(string file) => Path.Combine(fixedFolder, file + ".sha256");

    private string? ReadNote(string file)
    {
        try
        {
            return File.ReadAllText(NoteOf(file)).Trim();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The next swap writes over it.
        }
    }
}
