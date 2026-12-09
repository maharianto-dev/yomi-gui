namespace YomiGui.Models;

/// <summary>Torrent client preferences the user can adjust in settings.</summary>
public sealed record TorrentSettings
{
    /// <summary>The incoming peer port; 0 means no port has been chosen yet.</summary>
    public int Port { get; init; }

    /// <summary>Whether the DHT network is enabled.</summary>
    public bool Dht { get; init; } = true;

    /// <summary>Upload limit in kilobytes per second; 0 means unlimited.</summary>
    public int UploadLimitKbps { get; init; }

    /// <summary>Download limit in kilobytes per second; 0 means unlimited.</summary>
    public int DownloadLimitKbps { get; init; }

    /// <summary>Stop seeding once this share ratio is reached.</summary>
    public double SeedRatio { get; init; } = 1.0;

    /// <summary>Stop seeding after this many hours, even if the ratio is not reached.</summary>
    public double SeedHours { get; init; } = 24;
}
