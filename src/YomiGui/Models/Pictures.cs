using System.Text.RegularExpressions;

namespace YomiGui.Models;

/// <summary>A picture of a title, with a second address to try when the first has nothing.</summary>
public sealed record Picture(string Label, string Url, string? Fallback = null);

/// <summary>What AniList lists beyond the basic details of a title.</summary>
public sealed record AnimeExtras(IReadOnlyList<(string Title, string Url)> Episodes, IReadOnlyList<string> Creators)
{
    public static readonly AnimeExtras None = new([], []);
}

public static partial class Pictures
{
    public const int MaxEpisodeStills = 9;

    // Pictures are only ever loaded from these.
    private static readonly string[] Domains = ["anilist.co", "ytimg.com", "crunchyroll.com"];

    public static bool IsAllowed(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var parsed)
        && parsed.Scheme == Uri.UriSchemeHttps
        && Domains.Any(domain => parsed.Host == domain || parsed.Host.EndsWith("." + domain, StringComparison.Ordinal));

    /// <summary>The trailer's page, for the two video sites AniList names.</summary>
    public static string? TrailerUrl(AnimeInfo anime) => anime.TrailerId is { } id && VideoId().IsMatch(id)
        ? anime.TrailerSite?.ToLowerInvariant() switch
        {
            "youtube" => $"https://www.youtube.com/watch?v={id}",
            "dailymotion" => $"https://www.dailymotion.com/video/{id}",
            _ => null,
        }
        : null;

    /// <summary>Screenshots from the earliest episodes, which keeps spoilers to a minimum.</summary>
    public static IReadOnlyList<(string Title, string Url)> EarliestEpisodes(IEnumerable<(string? Title, string? Url)> episodes) =>
        episodes
            .Select((episode, position) => (episode.Url, Position: position,
                Title: string.IsNullOrWhiteSpace(episode.Title) ? $"Episode {position + 1}" : episode.Title.Trim()))
            .Where(episode => IsAllowed(episode.Url))
            .OrderBy(episode => EpisodeNumber().Match(episode.Title) is { Success: true } match
                && int.TryParse(match.Groups[1].Value, out var number) ? number : int.MaxValue)
            .ThenBy(episode => episode.Position)
            .Take(MaxEpisodeStills)
            .Select(episode => (episode.Title, episode.Url!))
            .ToList();

    /// <summary>Everything to look at for a title, real footage first and promotional art last.</summary>
    public static IReadOnlyList<Picture> For(AnimeInfo anime, AnimeExtras extras)
    {
        var pictures = new List<Picture>();
        var youTube = string.Equals(anime.TrailerSite, "youtube", StringComparison.OrdinalIgnoreCase)
            && anime.TrailerId is { } id && VideoId().IsMatch(id)
                ? $"https://i.ytimg.com/vi/{anime.TrailerId}"
                : null;

        if (youTube is not null)
        {
            for (var number = 1; number <= 3; number++)
            {
                pictures.Add(new Picture($"Trailer frame {number}", $"{youTube}/maxres{number}.jpg", $"{youTube}/mq{number}.jpg"));
            }
        }

        pictures.AddRange(extras.Episodes.Select(episode => new Picture(episode.Title, episode.Url)));

        if (IsAllowed(anime.TrailerThumbnail))
        {
            pictures.Add(youTube is null
                ? new Picture("Trailer thumbnail", anime.TrailerThumbnail!)
                : new Picture("Trailer thumbnail", $"{youTube}/maxresdefault.jpg", anime.TrailerThumbnail));
        }

        if (IsAllowed(anime.BannerUrl)) pictures.Add(new Picture("Banner art", anime.BannerUrl!));
        if (IsAllowed(anime.CoverUrl)) pictures.Add(new Picture("Cover art", anime.CoverUrl!));
        return pictures;
    }

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{6,20}\z")]
    private static partial Regex VideoId();

    [GeneratedRegex(@"episode\s+(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex EpisodeNumber();
}
