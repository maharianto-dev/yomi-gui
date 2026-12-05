using System.Globalization;
using Microsoft.AspNetCore.Components;
using YomiGui.Models;

namespace YomiGui.Services;

/// <summary>Sends a play or download request to the browser player, a local player or the download queue.</summary>
public sealed class PlayCoordinator(
    NavigationManager navigation,
    SettingsStore settings,
    LibraryStore library,
    ExternalPlayerService player,
    DownloadManager downloads)
{
    /// <summary>
    /// A series already in the history keeps its stored id, so a title renamed on AniList
    /// does not create a second history entry.
    /// </summary>
    public EpisodeRef Episode(AnimeInfo anime, int episode)
    {
        var number = episode.ToString(CultureInfo.InvariantCulture);
        return library.FindHistory(anime.Id) is { } known
            ? new EpisodeRef(known.AnimeId, known.Title, number)
            : new EpisodeRef(AnimeId.Create(anime.Title, anime.Id), anime.Title, number);
    }

    public static string WatchUrl(int animeId, int episode, string mode) =>
        $"watch/{animeId}/{episode}?mode={(mode == "dub" ? "dub" : "sub")}";

    public void Play(AnimeInfo anime, IReadOnlyList<int> episodes, string mode)
    {
        if (episodes.Count == 0) return;

        if (settings.Current.PlayTarget == "external")
        {
            PlayExternally(anime, episodes, mode);
        }
        else
        {
            navigation.NavigateTo(WatchUrl(anime.Id, episodes[0], mode));
        }
    }

    public void PlayExternally(AnimeInfo anime, IReadOnlyList<int> episodes, string mode, string? quality = null) =>
        player.Play(
            episodes.Select(number => Episode(anime, number)).ToList(),
            new PlaybackOptions(mode, quality ?? settings.Current.Quality));

    public int Download(AnimeInfo anime, IReadOnlyList<int> episodes, string mode, string? quality = null) =>
        downloads.Enqueue(
            episodes.Select(number => Episode(anime, number)),
            new PlaybackOptions(mode, quality ?? settings.Current.Quality),
            settings.DownloadFolder);
}
