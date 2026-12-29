using System.IO.Compression;
using System.Net.Sockets;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Infrastructure.Components;

/// <summary>
/// Brings the files of the approved list to a folder of the app (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E21).
/// A file only gets its name after its size and SHA-256 are the approved ones. The request is a plain address, the same for everyone (P11).
/// </summary>
/// <param name="folder">Where the files stay; only the tests give another one.</param>
/// <param name="connection">Who talks to the internet; only the tests give another one.</param>
/// <param name="silence">How long the other side may send nothing before the download is given up.</param>
public sealed class ComponentDownloads(string? folder = null, HttpMessageHandler? connection = null, TimeSpan? silence = null)
    : IComponentDownloads, IDisposable
{
    private const string UnfinishedExtension = ".part";
    private const int BufferBytes = 128 * 1024;

    private readonly string _folder = folder ?? DefaultFolder;
    private readonly TimeSpan _silence = silence ?? TimeSpan.FromMinutes(1);

    // Made when something is first downloaded: most of the time nobody asks for it. No limit for the whole download: on a slow connection
    // the largest one takes long, and that is fine while it moves.
    private readonly Lazy<HttpClient> _http = new(
        () => new HttpClient(connection ?? new SocketsHttpHandler { UseCookies = false }) { Timeout = Timeout.InfiniteTimeSpan });

    public static string DefaultFolder { get; } = AppDataFolder.In(ComponentSetupContract.DownloadsFolderName);

    public bool IsHere(ApprovedComponent component)
    {
        try
        {
            using var file = File.OpenRead(PathOf(component.Setup));
            return component.Setup.Matches(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public async Task<ComponentDownloadEnd> DownloadAsync(ApprovedComponent component, Action<int> progress, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);
        string unfinished = PathOf(component.Download) + UnfinishedExtension;
        try
        {
            if (!await FetchAsync(component, unfinished, progress, cancellationToken).ConfigureAwait(false))
            {
                return ComponentDownloadEnd.SiteOut;
            }

            bool isRight = KeepIfApproved(unfinished, component.Download)
                && (component.Setup == component.Download || await TakeOutAsync(component, cancellationToken).ConfigureAwait(false));
            return isRight ? ComponentDownloadEnd.Here : ComponentDownloadEnd.WrongFile;
        }
        finally
        {
            TryDelete(unfinished);
        }
    }

    public void Delete(ApprovedComponent component)
    {
        foreach (var file in new[] { component.Download, component.Setup }.Distinct())
        {
            TryDelete(PathOf(file));
            TryDelete(PathOf(file) + UnfinishedExtension);
        }
    }

    public void Dispose()
    {
        if (_http.IsValueCreated)
        {
            _http.Value.Dispose();
        }
    }

    /// <summary>False when the site does not give the file.</summary>
    private async Task<bool> FetchAsync(ApprovedComponent component, string path, Action<int> progress, CancellationToken cancellationToken)
    {
        using var quiet = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        quiet.CancelAfter(_silence);
        bool hasAnswered = false;
        try
        {
            using var answer = await _http.Value.GetAsync(component.Address, HttpCompletionOption.ResponseHeadersRead, quiet.Token).ConfigureAwait(false);
            if (!answer.IsSuccessStatusCode)
            {
                return false;
            }

            hasAnswered = true;
            await using var from = await answer.Content.ReadAsStreamAsync(quiet.Token).ConfigureAwait(false);
            await using var to = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, BufferBytes, useAsync: true);
            byte[] buffer = new byte[BufferBytes];
            long total = 0;
            int told = 0;

            // One byte more than the approved size already says it is another file: whoever sends without end does not fill the disk.
            while (total <= component.Download.Bytes && await from.ReadAsync(buffer, quiet.Token).ConfigureAwait(false) is > 0 and int read)
            {
                quiet.CancelAfter(_silence);
                await to.WriteAsync(buffer.AsMemory(0, read), quiet.Token).ConfigureAwait(false);
                total += read;
                int percent = (int)Math.Min(100, total * 100 / component.Download.Bytes);
                if (percent != told)
                {
                    told = percent;
                    progress(percent);
                }
            }

            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return hasAnswered ? throw new TimeoutException("the download stopped moving") : false;
        }
        catch (HttpRequestException ex) when (!hasAnswered && IsTheSite(ex))
        {
            return false;
        }
    }

    /// <summary>Its address was found, and nobody opened the door. With no internet the address is not found, or there is no way to it.</summary>
    private static bool IsTheSite(HttpRequestException ex) => ex.InnerException is SocketException
    {
        SocketErrorCode: SocketError.TimedOut or SocketError.ConnectionRefused or SocketError.ConnectionReset or SocketError.HostDown or SocketError.HostUnreachable,
    };

    /// <summary>The program inside the approved zip. Its name in there is not used for anything.</summary>
    private async Task<bool> TakeOutAsync(ApprovedComponent component, CancellationToken cancellationToken)
    {
        string zip = PathOf(component.Download);
        string unfinished = PathOf(component.Setup) + UnfinishedExtension;
        try
        {
            await using (var archive = await ZipFile.OpenReadAsync(zip, cancellationToken).ConfigureAwait(false))
            {
                if (archive.Entries.FirstOrDefault(entry => entry.Length == component.Setup.Bytes) is not { } program)
                {
                    return false;
                }

                await program.ExtractToFileAsync(unfinished, overwrite: true, cancellationToken).ConfigureAwait(false);
            }

            return KeepIfApproved(unfinished, component.Setup);
        }
        finally
        {
            TryDelete(unfinished);
            TryDelete(zip);
        }
    }

    /// <summary>Gives the file its name when it is the approved one.</summary>
    private bool KeepIfApproved(string unfinished, ApprovedFile file)
    {
        using (var content = File.OpenRead(unfinished))
        {
            if (!file.Matches(content))
            {
                return false;
            }
        }

        File.Move(unfinished, PathOf(file), overwrite: true);
        return true;
    }

    private string PathOf(ApprovedFile file) => Path.Combine(_folder, file.Name);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // In use, by an antivirus for instance: the next look or download tries again.
        }
    }
}
