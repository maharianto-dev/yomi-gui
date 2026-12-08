using YomiGui.Models;

namespace YomiGui.Services;

/// <summary>AniList metadata: search, details, rankings.</summary>
public interface IAniListClient
{
    Task<IReadOnlyList<AnimeInfo>> SearchAsync(string query, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<int, AnimeInfo>> ByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default);

    Task<AnimeInfo?> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>One page of a ranking. Music videos and adult titles are left out.</summary>
    Task<RankingPage> RankingAsync(
        RankingView view, RankingSort sort, int page, bool refresh = false, CancellationToken cancellationToken = default);

    /// <summary>Episode screenshots and the original creators of a title.</summary>
    Task<AnimeExtras> ExtrasAsync(int id, CancellationToken cancellationToken = default);
}
