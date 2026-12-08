using YomiGui.Models;

namespace YomiGui.Services.Feeds;

/// <summary>Retrieves the releases published by a single feed.</summary>
public interface IFeedSource
{
    /// <summary>Downloads and parses the feed at the given address.</summary>
    /// <param name="url">The feed address.</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    /// <returns>The releases contained in the feed.</returns>
    Task<IReadOnlyList<Release>> FetchAsync(Uri url, CancellationToken cancellationToken);
}
