using System.Net;
using System.Text;
using Velopack;
using Velopack.Logging;
using Velopack.Sources;

namespace GameStreamingHelper.Infrastructure.Updates;

/// <summary>
/// The newest stable version on the project's releases page (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, sections 3 and 5).
/// Not the sources of Velopack: the one for GitHub sees only the last 10 releases, where previews can push the stable one out, and the one
/// for a plain page sends the version of the app and of Windows (P11). Here the request is a plain address, the same for everyone.
/// </summary>
/// <param name="downloader">Who talks to the internet.</param>
/// <param name="releases">The releases page, ending in a slash.</param>
public sealed class StableReleaseSource(IFileDownloader downloader, Uri releases) : IUpdateSource
{
    private const double ListTimeoutMinutes = 1;
    private const double PackageTimeoutMinutes = 60;

    /// <summary>"latest" is the newest release that is neither a preview nor a draft. While that one has no installer there is no list,
    /// and so nothing to update to.</summary>
    public async Task<VelopackAssetFeed> GetReleaseFeed(
        IVelopackLogger logger, string? appId, string channel, Guid? stagingId = null, VelopackAsset? latestLocalRelease = null)
    {
        try
        {
            var address = new Uri(releases, $"latest/download/releases.{channel}.json");
            byte[] list = await downloader.DownloadBytes(address.AbsoluteUri, timeout: ListTimeoutMinutes).ConfigureAwait(false);
            return WithoutLooseDeltas(VelopackAssetFeed.FromJson(Encoding.UTF8.GetString(list)), latestLocalRelease);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return new VelopackAssetFeed();
        }
    }

    public Task DownloadReleaseEntry(
        IVelopackLogger logger, VelopackAsset releaseEntry, string localFile, Action<int> progress, CancellationToken cancelToken = default)
    {
        // By its own number, not "latest": a version published between the look and the download would be another one.
        var address = new Uri(releases, $"download/v{releaseEntry.Version}/{Uri.EscapeDataString(releaseEntry.FileName)}");
        return downloader.DownloadFile(address.AbsoluteUri, localFile, progress, timeout: PackageTimeoutMinutes, cancelToken: cancelToken);
    }

    /// <summary>A small update holds only what changed since the stable version before it, and nothing in it says so: over another version it
    /// could leave files of the two. The list names the version it was made from; whoever has another one downloads it whole.</summary>
    private static VelopackAssetFeed WithoutLooseDeltas(VelopackAssetFeed feed, VelopackAsset? local) =>
        local is not null && feed.Assets.Any(asset => asset.Type == VelopackAssetType.Full && asset.Version == local.Version)
            ? feed
            : new VelopackAssetFeed { Assets = [.. feed.Assets.Where(asset => asset.Type == VelopackAssetType.Full)] };
}
