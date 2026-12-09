namespace YomiGui.Models;

/// <summary>The lifecycle state of a torrent job.</summary>
public enum TorrentState
{
    /// <summary>Waiting to start downloading.</summary>
    Queued,

    /// <summary>Currently downloading.</summary>
    Downloading,

    /// <summary>Paused by the user.</summary>
    Paused,

    /// <summary>Download finished and seeding.</summary>
    Seeding,

    /// <summary>Download finished and seeding is done.</summary>
    Completed,

    /// <summary>The job failed; see <see cref="TorrentJob.Error"/>.</summary>
    Error,
}
