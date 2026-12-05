using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using YomiGui.Models;

namespace YomiGui.Services;

/// <summary>Anime metadata from AniList.</summary>
public sealed partial class AniListClient(HttpClient http, IMemoryCache cache)
{
    private const string Fields =
        "id idMal title { romaji english native } coverImage { extraLarge large } bannerImage description(asHtml: false) " +
        "episodes nextAiringEpisode { episode airingAt } status seasonYear startDate { year } format averageScore genres";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyList<AnimeInfo>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        var search = query.Replace('+', ' ').Trim();
        return PageAsync(
            $"search:{search}",
            $"query ($search: String) {{ Page(perPage: 25) {{ media(search: $search, type: ANIME) {{ {Fields} }} }} }}",
            new { search },
            cancellationToken);
    }

    public Task<IReadOnlyList<AnimeInfo>> TrendingAsync(CancellationToken cancellationToken = default) =>
        PageAsync(
            "trending",
            $"query {{ Page(perPage: 12) {{ media(type: ANIME, sort: TRENDING_DESC, isAdult: false) {{ {Fields} }} }} }}",
            new { },
            cancellationToken);

    public async Task<IReadOnlyDictionary<int, AnimeInfo>> ByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<int, AnimeInfo>();
        foreach (var batch in ids.Distinct().Order().Chunk(50))
        {
            var found = await PageAsync(
                $"ids:{string.Join(',', batch)}",
                $"query ($ids: [Int]) {{ Page(perPage: 50) {{ media(id_in: $ids, type: ANIME) {{ {Fields} }} }} }}",
                new { ids = batch },
                cancellationToken);
            foreach (var anime in found) result[anime.Id] = anime;
        }

        return result;
    }

    public async Task<AnimeInfo?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        (await ByIdsAsync([id], cancellationToken)).GetValueOrDefault(id);

    public static string CleanDescription(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        var text = LineBreakTag().Replace(html.ReplaceLineEndings(" "), "\n");
        text = WebUtility.HtmlDecode(AnyTag().Replace(text, string.Empty));
        return ExtraBlankLines().Replace(text, "\n\n").Trim();
    }

    private async Task<IReadOnlyList<AnimeInfo>> PageAsync(string key, string query, object variables, CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(key, out IReadOnlyList<AnimeInfo>? cached) && cached is not null) return cached;

        Response? body;
        try
        {
            using var response = await http.PostAsJsonAsync(string.Empty, new { query, variables }, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                throw new YomiException("AniList is rate limiting requests. Wait a minute and try again.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new YomiException($"AniList answered with HTTP {(int)response.StatusCode}.");
            }

            body = await response.Content.ReadFromJsonAsync<Response>(JsonOptions, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            throw new YomiException($"Could not reach AniList: {ex.Message}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new YomiException("AniList did not answer in time.");
        }

        var result = (body?.Data?.Page?.Media ?? []).Select(Map).ToList();
        cache.Set(key, (IReadOnlyList<AnimeInfo>)result, TimeSpan.FromMinutes(10));
        return result;
    }

    private static AnimeInfo Map(Media media) => new()
    {
        Id = media.Id,
        MalId = media.IdMal,
        Title = media.Title?.English ?? media.Title?.Romaji ?? media.Title?.Native ?? $"Anime {media.Id}",
        RomajiTitle = media.Title?.Romaji,
        NativeTitle = media.Title?.Native,
        CoverUrl = media.CoverImage?.ExtraLarge ?? media.CoverImage?.Large,
        BannerUrl = media.BannerImage,
        Description = CleanDescription(media.Description),
        Episodes = media.Episodes,
        NextEpisode = media.NextAiringEpisode?.Episode,
        NextAiringAt = media.NextAiringEpisode is { AiringAt: > 0 } next ? DateTimeOffset.FromUnixTimeSeconds(next.AiringAt) : null,
        Status = media.Status,
        Year = media.SeasonYear ?? media.StartDate?.Year,
        Format = media.Format,
        Score = media.AverageScore,
        Genres = media.Genres ?? [],
    };

    [GeneratedRegex(@"\s*<br\s*/?>\s*", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakTag();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"[ \t]*\n[ \t]*(\n[ \t]*)+")]
    private static partial Regex ExtraBlankLines();

    private sealed record Response(Data? Data);

    private sealed record Data(PageData? Page);

    private sealed record PageData(List<Media>? Media);

    private sealed record Media(
        int Id, int? IdMal, Title? Title, Cover? CoverImage, string? BannerImage, string? Description, int? Episodes,
        Airing? NextAiringEpisode, string? Status, int? SeasonYear, FuzzyDate? StartDate, string? Format,
        int? AverageScore, List<string>? Genres);

    private sealed record Title(string? Romaji, string? English, string? Native);

    private sealed record Cover(string? ExtraLarge, string? Large);

    private sealed record Airing(int Episode, long AiringAt);

    private sealed record FuzzyDate(int? Year);
}
