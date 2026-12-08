using YomiGui.Models;
using YomiGui.Services.Storage;

namespace YomiGui.Services.Feeds;

/// <summary>The user's feeds, saved in feeds.json.</summary>
public sealed class FeedStore
{
    private readonly JsonFileStore<FeedsDocument> _store;
    private readonly TimeProvider _time;

    /// <summary>Creates the store, reading and writing feeds at <paramref name="paths"/>.FeedsFile and timestamping entries with <paramref name="time"/>.</summary>
    public FeedStore(AppPaths paths, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        _store = new JsonFileStore<FeedsDocument>(paths.FeedsFile, () => new([]));
        _store.Changed += () => Changed?.Invoke();
    }

    /// <summary>Raised after the feeds change and have been written to disk.</summary>
    public event Action? Changed;

    /// <summary>All feeds, newest <see cref="Feed.CreatedAt"/> first.</summary>
    public IReadOnlyList<Feed> All
    {
        get
        {
            List<Feed> ordered = [.. _store.Current.Feeds];
            ordered.Sort((a, b) => b.CreatedAt.CompareTo(a.CreatedAt));
            return ordered;
        }
    }

    /// <summary>The feed with <paramref name="id"/>, or null when it does not exist.</summary>
    public Feed? Get(Guid id) =>
        _store.Current.Feeds.FirstOrDefault(feed => feed.Id == id);

    /// <summary>All feeds watching the anime with <paramref name="aniListId"/>.</summary>
    public IReadOnlyList<Feed> ForAnime(int aniListId) =>
        [.. _store.Current.Feeds.Where(feed => feed.AniListId == aniListId)];

    /// <summary>Creates a new feed, active and not auto-downloading, timestamped with now.</summary>
    public Feed Add(int aniListId, string title, string query, FeedLanguage language, string? group, string? resolution, string? rawUrl)
    {
        ArgumentException.ThrowIfNullOrEmpty(title);
        ArgumentException.ThrowIfNullOrEmpty(query);
        var feed = new Feed
        {
            Id = Guid.NewGuid(),
            AniListId = aniListId,
            Title = title,
            Query = query,
            Language = language,
            Group = group,
            Resolution = resolution,
            RawUrl = rawUrl,
            Active = true,
            AutoDownload = false,
            CreatedAt = _time.GetUtcNow(),
        };
        _store.Update(document => document with { Feeds = [.. document.Feeds, feed] });
        return feed;
    }

    /// <summary>Replaces the feed with <paramref name="id"/> using <paramref name="change"/>, returning the new value. Throws when the id is unknown or the id itself changes.</summary>
    public Feed Update(Guid id, Func<Feed, Feed> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var existing = Get(id) ?? throw new KeyNotFoundException($"No feed with id {id}.");
        var updated = change(existing);
        if (updated.Id != id)
        {
            throw new InvalidOperationException("A feed's Id cannot change.");
        }

        _store.Update(document => document with
        {
            Feeds = [.. document.Feeds.Select(feed => feed.Id == id ? updated : feed)],
        });
        return updated;
    }

    /// <summary>Pauses or resumes the feed with <paramref name="id"/>.</summary>
    public void SetActive(Guid id, bool active) =>
        Update(id, feed => feed with { Active = active });

    /// <summary>Deletes the feed with <paramref name="id"/>; does nothing when it does not exist.</summary>
    public void Remove(Guid id)
    {
        if (Get(id) is null)
        {
            return;
        }

        _store.Update(document => document with { Feeds = [.. document.Feeds.Where(feed => feed.Id != id)] });
    }
}
