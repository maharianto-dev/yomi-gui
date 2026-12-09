using YomiGui.Models;
using YomiGui.Services.Storage;

namespace YomiGui.Services.Watchlist;

/// <summary>The user's watchlist, saved in watchlist.json.</summary>
public sealed class WatchlistStore
{
    private readonly JsonFileStore<WatchlistDocument> _store;
    private readonly TimeProvider _time;

    /// <summary>Creates the store, reading and writing the watchlist at <paramref name="paths"/>.WatchlistFile and timestamping entries with <paramref name="time"/>.</summary>
    public WatchlistStore(AppPaths paths, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        _store = new JsonFileStore<WatchlistDocument>(paths.WatchlistFile, () => new([]));
        _store.Changed += () => Changed?.Invoke();
    }

    /// <summary>Raised after the watchlist changes and has been written to disk.</summary>
    public event Action? Changed;

    /// <summary>All entries, newest <see cref="WatchlistEntry.UpdatedAt"/> first.</summary>
    public IReadOnlyList<WatchlistEntry> All
    {
        get
        {
            List<WatchlistEntry> ordered = [.. _store.Current.Entries];
            ordered.Sort((a, b) => b.UpdatedAt.CompareTo(a.UpdatedAt));
            return ordered;
        }
    }

    /// <summary>The entry for <paramref name="aniListId"/>, or null when not on the watchlist.</summary>
    public WatchlistEntry? Get(int aniListId) =>
        _store.Current.Entries.FirstOrDefault(entry => entry.AniListId == aniListId);

    /// <summary>Adds the anime, or refreshes an existing entry's status, title, and cover.</summary>
    public void SetStatus(int aniListId, string title, string? coverUrl, WatchStatus status)
    {
        ArgumentException.ThrowIfNullOrEmpty(title);
        var now = _time.GetUtcNow();
        _store.Update(document =>
        {
            var existing = document.Entries.FirstOrDefault(entry => entry.AniListId == aniListId);
            var next = existing is null
                ? new WatchlistEntry
                {
                    AniListId = aniListId,
                    Title = title,
                    CoverUrl = coverUrl,
                    Status = status,
                    AddedAt = now,
                    UpdatedAt = now,
                }
                : existing with { Title = title, CoverUrl = coverUrl, Status = status, UpdatedAt = now };
            return document with { Entries = [.. document.Entries.Where(entry => entry.AniListId != aniListId), next] };
        });
    }

    /// <summary>Records that the user dismissed the Mark-as-Completed suggestion at <paramref name="episode"/>; throws when the anime is not on the watchlist.</summary>
    /// <exception cref="InvalidOperationException">The anime is not on the watchlist.</exception>
    public void DismissSuggestion(int aniListId, int episode)
    {
        if (Get(aniListId) is null)
        {
            throw new InvalidOperationException($"{aniListId} is not on the watchlist.");
        }

        _store.Update(document => document with
        {
            Entries =
            [
                .. document.Entries.Select(entry =>
                    entry.AniListId == aniListId ? entry with { DismissedAtEpisode = episode } : entry),
            ]
        });
    }

    /// <summary>Removes the anime from the watchlist; does nothing when it is not there.</summary>
    public void Remove(int aniListId)
    {
        if (Get(aniListId) is null)
        {
            return;
        }

        _store.Update(document =>
            document with { Entries = [.. document.Entries.Where(entry => entry.AniListId != aniListId)] });
    }
}
