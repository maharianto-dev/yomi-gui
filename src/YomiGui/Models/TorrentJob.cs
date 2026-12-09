namespace YomiGui.Models;

/// <summary>A single torrent the user is downloading or seeding.</summary>
public sealed record TorrentJob
{
    /// <summary>The torrent's info hash, lower-case hex; the unique key of the job.</summary>
    public required string InfoHash { get; init; }

    /// <summary>The guid of the release this torrent belongs to.</summary>
    public required string ReleaseGuid { get; init; }

    /// <summary>The feed that added this torrent, when it came from one.</summary>
    public Guid? FeedId { get; init; }

    /// <summary>The torrent or release name.</summary>
    public required string Name { get; init; }

    /// <summary>A magnet URI or a .torrent file URL.</summary>
    public required string Source { get; init; }

    /// <summary>Where the completed download is saved.</summary>
    public required string SavePath { get; init; }

    /// <summary>Whether pieces are downloaded in order so playback can start early.</summary>
    public bool Sequential { get; init; }

    /// <summary>The current lifecycle state.</summary>
    public TorrentState State { get; init; }

    /// <summary>Download progress, from 0 to 1.</summary>
    public double Progress { get; init; }

    /// <summary>Bytes uploaded across all engine sessions.</summary>
    public long TotalUploaded { get; init; }

    /// <summary>Bytes downloaded across all engine sessions.</summary>
    public long TotalDownloaded { get; init; }

    /// <summary>The last engine byte-uploaded counter value seen in the current engine session.</summary>
    public long SessionUploaded { get; init; }

    /// <summary>The last engine byte-downloaded counter value seen in the current engine session.</summary>
    public long SessionDownloaded { get; init; }

    /// <summary>The share ratio achieved while seeding.</summary>
    public double Ratio { get; init; }

    /// <summary>When seeding started, if it has.</summary>
    public DateTimeOffset? SeedingSince { get; init; }

    /// <summary>When the job was added.</summary>
    public required DateTimeOffset AddedAt { get; init; }

    /// <summary>The error message when <see cref="State"/> is <see cref="TorrentState.Error"/>.</summary>
    public string? Error { get; init; }
}
