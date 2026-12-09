using System.Collections.Concurrent;
using YomiGui.Models;
using YomiGui.Services.Notifications;
using YomiGui.Services.Torrents;

namespace YomiGui.Services.Feeds;

/// <summary>Checks feeds for new episodes, notifies once per new episode, auto-downloads new episodes when enabled, and caches the latest results.</summary>
public sealed class FeedChecker(
    FeedStore feeds,
    IFeedSource source,
    NotificationCenter notifications,
    ITorrentQueue torrents,
    TimeProvider time,
    ILogger<FeedChecker> logger)
{
    private readonly ConcurrentDictionary<Guid, IReadOnlyList<Release>> _latest = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _gates = new();

    /// <summary>Fetches releases for an arbitrary URL without touching any feed state.</summary>
    /// <param name="url">The feed URL to fetch.</param>
    /// <param name="seasonQuery">The search query whose season the releases are filtered to, or null to keep all (raw URL feeds).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The releases returned by the source.</returns>
    public async Task<IReadOnlyList<Release>> PreviewAsync(Uri url, string? seasonQuery, CancellationToken ct)
    {
        var releases = await source.FetchAsync(url, ct);
        return seasonQuery is null ? releases : SeasonFilter.Apply(seasonQuery, releases);
    }

    /// <summary>Returns the releases cached from the last check of a feed, or null if it has never been checked.</summary>
    /// <param name="feedId">The feed to look up.</param>
    /// <returns>The latest cached releases, or null.</returns>
    public IReadOnlyList<Release>? Latest(Guid feedId)
        => _latest.TryGetValue(feedId, out var releases) ? releases : null;

    /// <summary>Fetches a feed, records newly seen episodes, notifies about new ones, and updates the stored feed.</summary>
    /// <param name="feedId">The feed to check.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The check result with the fetched releases and new episodes.</returns>
    /// <exception cref="KeyNotFoundException">The feed does not exist.</exception>
    public async Task<FeedCheckResult> CheckAsync(Guid feedId, CancellationToken ct)
    {
        var gate = _gates.GetOrAdd(feedId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            return await CheckCoreAsync(feedId, ct);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<FeedCheckResult> CheckCoreAsync(Guid feedId, CancellationToken ct)
    {
        var feed = feeds.Get(feedId) ?? throw new KeyNotFoundException($"Feed {feedId} was not found.");
        var fetched = await source.FetchAsync(NyaaUrlBuilder.For(feed), ct);
        var releases = string.IsNullOrWhiteSpace(feed.RawUrl) ? SeasonFilter.Apply(feed.Query, fetched) : fetched;
        _latest[feedId] = releases;

        // A feed deleted while the fetch was awaited is not an error: there is nothing left to record.
        if (feeds.Get(feedId) is null) return new FeedCheckResult(releases, []);

        var fresh = releases.Where(r => !feed.SeenGuids.Contains(r.Guid)).ToList();
        var newEpisodes = fresh
            .Select(r => r.Episode)
            .OfType<int>()
            .Distinct()
            .Where(e => !feed.SeenEpisodes.Contains(e))
            .Order()
            .ToList();

        if (feed.LastCheckedAt is not null)
        {
            foreach (var episode in newEpisodes)
            {
                var release = fresh
                    .Where(r => r.Episode == episode)
                    .OrderByDescending(r => r.PublishedAt)
                    .First();
                notifications.Add(
                    NotificationKind.NewEpisode,
                    $"{feed.Title} — episode {episode}",
                    release.Title,
                    $"feeds/{feed.Id}?release={Uri.EscapeDataString(release.Guid)}");
            }

            foreach (var release in fresh.Where(r => r.Episode is null))
            {
                notifications.Add(
                    NotificationKind.NewEpisode,
                    $"{feed.Title} — new release",
                    release.Title,
                    $"feeds/{feed.Id}?release={Uri.EscapeDataString(release.Guid)}");
            }
        }

        if (feed.AutoDownload && feed.LastCheckedAt is not null)
        {
            await AutoDownloadAsync(feed, fresh, newEpisodes, ct);
        }

        feeds.Update(feedId, f => f with
        {
            SeenGuids = [.. f.SeenGuids.Concat(releases.Select(r => r.Guid)).ToHashSet()],
            SeenEpisodes = [.. f.SeenEpisodes.Concat(newEpisodes).Distinct().Order()],
            LastCheckedAt = time.GetUtcNow(),
        });

        return new FeedCheckResult(releases, newEpisodes);
    }

    private async Task AutoDownloadAsync(Feed feed, List<Release> fresh, List<int> newEpisodes, CancellationToken ct)
    {
        foreach (var episode in newEpisodes)
        {
            if (fresh.Where(r => r.Episode == episode).Any(r => torrents.Contains(r.Guid)))
            {
                continue;
            }

            var best = ReleasePicker.Pick([.. fresh.Where(r => r.Episode == episode)], feed.Group, feed.Resolution)
                ?? throw new InvalidOperationException(
                    $"No candidate release for episode {episode} of feed {feed.Title}.");
            await torrents.AddDownloadAsync(best, feed.Id, ct);
        }
    }

    /// <summary>Checks every active feed, logging and notifying about failures without stopping the sweep.</summary>
    /// <param name="ct">Cancellation token.</param>
    public async Task CheckAllAsync(CancellationToken ct)
    {
        foreach (var feed in feeds.All.Where(f => f.Active))
        {
            try
            {
                await CheckAsync(feed.Id, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Feed {FeedId} check failed", feed.Id);
                notifications.Add(
                    NotificationKind.Error,
                    $"Feed check failed: {feed.Title}",
                    ex.Message,
                    $"feeds/{feed.Id}");
            }
        }
    }
}
