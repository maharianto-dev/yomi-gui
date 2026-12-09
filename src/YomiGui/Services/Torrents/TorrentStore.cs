using YomiGui.Models;
using YomiGui.Services.Storage;

namespace YomiGui.Services.Torrents;

/// <summary>The user's torrent jobs, saved in torrents.json.</summary>
public sealed class TorrentStore
{
    private readonly JsonFileStore<TorrentsDocument> _store;

    /// <summary>Creates the store, reading and writing torrents at <paramref name="paths"/>.TorrentsFile.</summary>
    public TorrentStore(AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _store = new JsonFileStore<TorrentsDocument>(paths.TorrentsFile, () => new([]));
        _store.Changed += () => Changed?.Invoke();
    }

    /// <summary>Raised after the torrents change and have been written to disk.</summary>
    public event Action? Changed;

    /// <summary>All torrent jobs, newest <see cref="TorrentJob.AddedAt"/> first.</summary>
    public IReadOnlyList<TorrentJob> All
    {
        get
        {
            List<TorrentJob> ordered = [.. _store.Current.Jobs];
            ordered.Sort((a, b) => b.AddedAt.CompareTo(a.AddedAt));
            return ordered;
        }
    }

    /// <summary>The job with <paramref name="infoHash"/>, or null when it does not exist.</summary>
    public TorrentJob? Get(string infoHash) =>
        _store.Current.Jobs.FirstOrDefault(job => job.InfoHash == infoHash);

    /// <summary>Adds <paramref name="job"/>. Throws when a job with the same <see cref="TorrentJob.InfoHash"/> already exists.</summary>
    public void Add(TorrentJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (Get(job.InfoHash) is not null)
        {
            throw new InvalidOperationException($"A torrent with info hash {job.InfoHash} already exists.");
        }

        _store.Update(document => document with { Jobs = [.. document.Jobs, job] });
    }

    /// <summary>Replaces the job with <paramref name="infoHash"/> using <paramref name="change"/>, returning the new value. Throws when the info hash is unknown.</summary>
    public TorrentJob Update(string infoHash, Func<TorrentJob, TorrentJob> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var existing = Get(infoHash) ?? throw new KeyNotFoundException($"No torrent with info hash {infoHash}.");
        var updated = change(existing);
        _store.Update(document => document with
        {
            Jobs = [.. document.Jobs.Select(job => job.InfoHash == infoHash ? updated : job)],
        });
        return updated;
    }

    /// <summary>Deletes the job with <paramref name="infoHash"/>.</summary>
    public void Remove(string infoHash)
    {
        if (Get(infoHash) is null)
        {
            return;
        }

        _store.Update(document => document with { Jobs = [.. document.Jobs.Where(job => job.InfoHash != infoHash)] });
    }
}
