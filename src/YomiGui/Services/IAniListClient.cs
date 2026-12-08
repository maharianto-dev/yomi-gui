using YomiGui.Models;

namespace YomiGui.Services;

/// <summary>AniList metadata: search, details, rankings.</summary>
public interface IAniListClient
{
    /// <summary>Titles matching a search query.</summary>
    Task<IReadOnlyList<AnimeInfo>> SearchAsync(string query, CancellationToken cancellationToken = default);

    /// <summary>Several titles at once, keyed by AniList id; unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<int, AnimeInfo>> ByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default);

    /// <summary>One title, or null if AniList does not know the id.</summary>
    Task<AnimeInfo?> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>One page of a ranking. Music videos and adult titles are left out.</summary>
    Task<RankingPage> RankingAsync(
        RankingView view, RankingSort sort, int page, bool refresh = false, CancellationToken cancellationToken = default);

    /// <summary>Episode screenshots and the original creators of a title.</summary>
    Task<AnimeExtras> ExtrasAsync(int id, CancellationToken cancellationToken = default);
}
