namespace YomiGui.Models;

/// <summary>One search the feed watcher runs against a torrent indexer.</summary>
public sealed record Feed
{
    public required Guid Id { get; init; }
    public required int AniListId { get; init; }

    /// <summary>The anime title this feed searches for.</summary>
    public required string Title { get; init; }

    /// <summary>The exact query string sent to the indexer.</summary>
    public required string Query { get; init; }
    public required FeedLanguage Language { get; init; }
    public string? Group { get; init; }
    public string? Resolution { get; init; }
    public string? RawUrl { get; init; }
    public required bool Active { get; init; }
    public required bool AutoDownload { get; init; }
    public IReadOnlyList<int> SeenEpisodes { get; init; } = [];
    public IReadOnlyList<string> SeenGuids { get; init; } = [];
    public DateTimeOffset? LastCheckedAt { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}
