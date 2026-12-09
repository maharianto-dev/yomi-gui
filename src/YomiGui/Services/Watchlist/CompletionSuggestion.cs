using YomiGui.Models;

namespace YomiGui.Services.Watchlist;

/// <summary>Decides whether to suggest marking a watchlist entry as completed.</summary>
public static class CompletionSuggestion
{
    /// <summary>
    /// True only when the entry is still unwatched-completed, the anime has finished airing,
    /// the user has watched every episode, and any earlier dismissal is for an older episode.
    /// </summary>
    /// <param name="anime">The anime's AniList information.</param>
    /// <param name="entry">The watchlist entry, or null when the anime is not on the watchlist.</param>
    /// <param name="watchedEpisode">The most recent episode recorded as watched, if any.</param>
    /// <returns>Whether the Mark-as-Completed suggestion should be shown.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="anime"/> is null.</exception>
    public static bool ShouldSuggest(AnimeInfo anime, WatchlistEntry? entry, int? watchedEpisode)
    {
        ArgumentNullException.ThrowIfNull(anime);

        return entry is not null
            && entry.Status is not WatchStatus.Completed
            && anime.Status == "FINISHED"
            && anime.Episodes is > 0
            && watchedEpisode >= anime.Episodes
            && (entry.DismissedAtEpisode is null || watchedEpisode > entry.DismissedAtEpisode);
    }
}
