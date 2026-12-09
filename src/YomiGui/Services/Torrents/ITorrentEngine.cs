namespace YomiGui.Services.Torrents;

/// <summary>Adds, controls, and inspects torrents through a torrent backend.</summary>
public interface ITorrentEngine
{
    /// <summary>Adds a torrent from a magnet URI or an http(s) .torrent URL, starts it, returns lower-case hex v1-or-v2 info hash.</summary>
    Task<string> AddAsync(string source, string savePath, bool sequential, CancellationToken cancellationToken);

    /// <summary>Pauses a running torrent without losing data.</summary>
    Task PauseAsync(string infoHash, CancellationToken cancellationToken);

    /// <summary>Resumes a paused or stopped torrent.</summary>
    Task ResumeAsync(string infoHash, CancellationToken cancellationToken);

    /// <summary>Stops the torrent (used when seeding limits are reached); keeps it in the engine.</summary>
    Task StopAsync(string infoHash, CancellationToken cancellationToken);

    /// <summary>Removes the torrent from the engine, optionally deleting its downloaded files.</summary>
    Task RemoveAsync(string infoHash, bool deleteFiles, CancellationToken cancellationToken);

    /// <summary>Null when the engine does not hold this torrent.</summary>
    TorrentStatus? GetStatus(string infoHash);

    /// <summary>Waits for metadata and returns the index of the largest file (the episode video).</summary>
    Task<int> MainFileIndexAsync(string infoHash, CancellationToken cancellationToken);

    /// <summary>
    /// Opens a seekable stream over a file of a torrent added for streaming; null when the engine does not hold the
    /// torrent, it was not added for streaming, or the file index is out of range. Opening a new stream closes the
    /// previous one for the same torrent, since MonoTorrent allows one at a time.
    /// </summary>
    Task<TorrentFileStream?> TryOpenStreamAsync(string infoHash, int fileIndex, CancellationToken cancellationToken);
}
