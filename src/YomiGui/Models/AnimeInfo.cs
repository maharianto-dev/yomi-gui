namespace YomiGui.Models;

public sealed record AnimeInfo
{
    public required int Id { get; init; }
    public int? MalId { get; init; }
    public required string Title { get; init; }
    public string? RomajiTitle { get; init; }
    public string? NativeTitle { get; init; }
    public string? CoverUrl { get; init; }
    public string? BannerUrl { get; init; }
    public string? Description { get; init; }
    public int? Episodes { get; init; }
    public int? NextEpisode { get; init; }
    public DateTimeOffset? NextAiringAt { get; init; }
    public string? Status { get; init; }
    public int? Year { get; init; }
    public string? Format { get; init; }
    public int? Score { get; init; }
    public IReadOnlyList<string> Genres { get; init; } = [];
    public IReadOnlyList<string> Studios { get; init; } = [];
    public int? Popularity { get; init; }
    public string? SiteUrl { get; init; }
    public string? TrailerSite { get; init; }
    public string? TrailerId { get; init; }
    public string? TrailerThumbnail { get; init; }

    /// <summary>The published episode total, otherwise the released count.</summary>
    public int ListedEpisodes => Episodes is > 0 ? Episodes.Value : NextEpisode is > 1 ? NextEpisode.Value - 1 : 0;

    public bool IsReleased(int episode) =>
        Status != "NOT_YET_RELEASED" && (NextEpisode is not > 0 || episode < NextEpisode.Value);

    public int ReleasedEpisodes =>
        Status == "NOT_YET_RELEASED" ? 0
        : NextEpisode is > 0 ? Math.Min(NextEpisode.Value - 1, ListedEpisodes)
        : ListedEpisodes;
}
