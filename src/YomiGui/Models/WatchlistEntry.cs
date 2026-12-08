namespace YomiGui.Models;

/// <summary>One anime tracked on the user's watchlist.</summary>
public sealed record WatchlistEntry
{
    public required int AniListId { get; init; }
    public required string Title { get; init; }
    public string? CoverUrl { get; init; }
    public required WatchStatus Status { get; init; }
    public required DateTimeOffset AddedAt { get; init; }
    public required DateTimeOffset UpdatedAt { get; init; }
}
