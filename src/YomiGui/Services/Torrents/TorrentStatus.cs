using YomiGui.Models;

namespace YomiGui.Services.Torrents;

/// <summary>A point-in-time snapshot of a torrent held by an <see cref="ITorrentEngine"/>.</summary>
/// <param name="InfoHash">Lower-case hex v1-or-v2 info hash identifying the torrent.</param>
/// <param name="Name">The torrent or magnet display name.</param>
/// <param name="State">The mapped lifecycle state.</param>
/// <param name="Progress">Completion as a fraction from 0 to 1.</param>
/// <param name="DownloadRate">Current download rate in bytes per second.</param>
/// <param name="UploadRate">Current upload rate in bytes per second.</param>
/// <param name="Peers">Number of connected peers.</param>
/// <param name="BytesDownloaded">Total bytes received so far.</param>
/// <param name="BytesUploaded">Total bytes sent so far.</param>
/// <param name="Error">Failure message when the torrent is in the error state; otherwise null.</param>
public sealed record TorrentStatus(
    string InfoHash,
    string Name,
    TorrentState State,
    double Progress,
    long DownloadRate,
    long UploadRate,
    int Peers,
    long BytesDownloaded,
    long BytesUploaded,
    string? Error);
