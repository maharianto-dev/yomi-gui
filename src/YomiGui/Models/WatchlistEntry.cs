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

    /// <summary>History episode at which the user dismissed the Mark-as-Completed suggestion; it reappears once a later episode is recorded.</summary>
    public int? DismissedAtEpisode { get; init; }
}
