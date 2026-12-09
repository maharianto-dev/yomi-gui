using YomiGui.Models;

namespace YomiGui.Services.Torrents;

/// <summary>Queues releases for download.</summary>
public interface ITorrentQueue
{
    /// <summary>Adds a release for regular download; throws when it has already been added.</summary>
    /// <param name="release">The release to download.</param>
    /// <param name="feedId">The feed that contributed the release, when applicable.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The created torrent job.</returns>
    Task<TorrentJob> AddDownloadAsync(Release release, Guid? feedId, CancellationToken cancellationToken);

    /// <summary>Whether a release with this feed guid is already a torrent job.</summary>
    bool Contains(string releaseGuid);
}
