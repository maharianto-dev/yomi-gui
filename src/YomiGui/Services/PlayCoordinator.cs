using System.Globalization;
using Microsoft.AspNetCore.Components;
using YomiGui.Models;
using YomiGui.Services.Streaming;
using YomiGui.Services.Torrents;

namespace YomiGui.Services;

/// <summary>Sends a play or download request to the browser player, a local player or the download queue.</summary>
public sealed class PlayCoordinator(
    NavigationManager navigation,
    SettingsStore settings,
    LibraryStore library,
    ExternalPlayerService player,
    DownloadManager downloads,
    TorrentManager torrents,
    ITorrentEngine engine,
    TorrentStreamKey streamKey,
    StreamRelay relay)
{
    /// <summary>Whether torrent streams can play: they need a local player, the browser cannot open them.</summary>
    public bool CanStreamTorrents => settings.Current.PlayTarget == "external";

    /// <summary>
    /// A series already in the history keeps its stored id, so a title renamed on AniList
    /// does not create a second history entry.
    /// </summary>
    public EpisodeRef Episode(AnimeInfo anime, int episode) => EpisodeFor(anime.Id, anime.Title, episode);

    private EpisodeRef EpisodeFor(int aniListId, string title, int episode)
    {
        var number = episode.ToString(CultureInfo.InvariantCulture);
        return library.FindHistory(aniListId) is { } known
            ? new EpisodeRef(known.AnimeId, known.Title, number)
            : new EpisodeRef(AnimeId.Create(title, aniListId), title, number);
    }

    /// <summary>
    /// Adds a release as a sequential torrent and plays it in the local player as it downloads,
    /// reusing the stream job when the release was already added for streaming.
    /// </summary>
    public async Task StreamTorrentAsync(Feed feed, Release release, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(release);
        if (!CanStreamTorrents)
        {
            throw new InvalidOperationException("Streaming needs a local player. Choose it under Play in, in Settings.");
        }

        var episode = release.Episode ?? throw new InvalidOperationException("Only single-episode releases can be streamed.");
        var job = torrents.Jobs.FirstOrDefault(j => j.ReleaseGuid == release.Guid && j.Sequential)
            ?? await torrents.AddStreamAsync(release, feed.Id, cancellationToken);
        var reference = EpisodeFor(feed.AniListId, feed.Title, episode);
        player.PlayStream(reference, ct => StreamAddressAsync(job.InfoHash, ct));
    }

    private async Task<string> StreamAddressAsync(string infoHash, CancellationToken cancellationToken)
        => relay.LoopbackAddress() + TorrentStreamEndpoint.PathFor(infoHash, await engine.MainFileIndexAsync(infoHash, cancellationToken), streamKey);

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
            [.. episodes.Select(number => Episode(anime, number))],
            new PlaybackOptions(mode, quality ?? settings.Current.Quality));

    public int Download(AnimeInfo anime, IReadOnlyList<int> episodes, string mode, string? quality = null) =>
        downloads.Enqueue(
            episodes.Select(number => Episode(anime, number)),
            new PlaybackOptions(mode, quality ?? settings.Current.Quality),
            settings.DownloadFolder);
}
