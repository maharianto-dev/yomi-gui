using YomiGui.Models;

namespace YomiGui.Services.Provider;

/// <summary>Turns an episode reference into the links to play, following the user's quality and subtitle choice.</summary>
public sealed class StreamResolver(IAniListClient aniList, ProviderClient provider, LibraryStore library)
{
    public async Task<StreamResolution> ResolveAsync(EpisodeRef episode, PlaybackOptions options, CancellationToken cancellationToken)
    {
        if (!Services.AnimeId.TryGetAniListId(episode.AnimeId, out var aniListId))
        {
            throw new YomiException("This history entry has no AniList number.");
        }

        var anime = await aniList.GetAsync(aniListId, cancellationToken)
            ?? throw new YomiException("AniList does not know this title.");
        if (!int.TryParse(episode.Episode, out var number) || number < 1 || number > anime.ListedEpisodes || !anime.IsReleased(number))
        {
            throw new YomiException($"Episode {episode.Episode} is not available.");
        }

        var mode = options.Mode == "dub" ? "dub" : "sub";
        var (links, tracks) = await provider.FetchAsync(
            episode.AnimeId, anime.MalId is > 0 ? anime.MalId.Value : aniListId, episode.Episode, mode, cancellationToken);

        var selected = ProviderClient.SelectQuality(links, options.Quality);
        var subtitle = ProviderClient.SelectSubtitle(tracks, library.Subtitles);
        return new StreamResolution(links, selected.Url, subtitle?.Url, tracks)
        {
            MalId = anime.MalId is > 0 ? anime.MalId.Value : aniListId,
        };
    }
}
