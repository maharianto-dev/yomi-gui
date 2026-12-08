using YomiGui.Models;

namespace YomiGui.Services.Feeds;

/// <summary>The outcome of checking one feed: everything fetched and the episodes not seen before.</summary>
/// <param name="Releases">All releases returned by the source for this check.</param>
/// <param name="NewEpisodes">Episode numbers that were not in the feed's seen list, ascending.</param>
public sealed record FeedCheckResult(IReadOnlyList<Release> Releases, IReadOnlyList<int> NewEpisodes);
