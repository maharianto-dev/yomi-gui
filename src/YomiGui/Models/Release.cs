namespace YomiGui.Models;

/// <summary>One torrent release seen by a feed watcher.</summary>
public sealed record Release
{
    public required string Guid { get; init; }
    public required string Title { get; init; }
    public string? Magnet { get; init; }
    public string? TorrentUrl { get; init; }
    public string? InfoHash { get; init; }
    public long Size { get; init; }
    public int Seeders { get; init; }
    public required DateTimeOffset PublishedAt { get; init; }
    public int? Episode { get; init; }
}
