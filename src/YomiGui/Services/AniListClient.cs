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
        "episodes nextAiringEpisode { episode airingAt } status seasonYear startDate { year } format averageScore genres " +
        "popularity siteUrl trailer { id site thumbnail } studios(isMain: true) { nodes { name } }";

    public const int RankingPageSize = 24;

    // As in Yomi Recommends: rankings are reused for six hours and title extras for a day.
    private static readonly TimeSpan RankingLifetime = TimeSpan.FromHours(6);
    private static readonly TimeSpan ExtrasLifetime = TimeSpan.FromDays(1);
    private static readonly TimeSpan StaleLimit = TimeSpan.FromDays(7);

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

    /// <summary>One page of a ranking. Music videos and adult titles are left out.</summary>
    public async Task<RankingPage> RankingAsync(
        RankingView view, RankingSort sort, int page, bool refresh = false, CancellationToken cancellationToken = default)
    {
        var season = view.Season is null ? "" : ", season: $season, seasonYear: $seasonYear";
        var declared = view.Season is null ? "" : ", $season: MediaSeason, $seasonYear: Int";
        var query = $"query ($page: Int, $sort: [MediaSort]{declared}) {{ Page(page: $page, perPage: {RankingPageSize}) {{ pageInfo {{ hasNextPage }} " +
            $"media(type: ANIME, sort: $sort, isAdult: false, format_not_in: [MUSIC]{season}) {{ {Fields} }} }} }}";
        var variables = new Dictionary<string, object> { ["page"] = page, ["sort"] = sort.AniList };
        if (view.Season is not null)
        {
            variables["season"] = view.Season.Name;
            variables["seasonYear"] = view.Season.Year;
        }

        var (result, warning) = await SavedAsync(
            $"ranking:{view.Season?.Name}:{view.Season?.Year}:{sort.Key}:{page}",
            RankingLifetime,
            refresh,
            async () =>
            {
                var data = (await SendAsync<Response>(query, variables, cancellationToken))?.Data?.Page
                    ?? throw new YomiException("AniList sent an answer Yomi does not understand.");
                return new RankingPage((data.Media ?? []).Select(Map).ToList(), data.PageInfo?.HasNextPage ?? false);
            });
        return result with { Warning = warning };
    }

    /// <summary>Episode screenshots and the original creators of a title.</summary>
    public async Task<AnimeExtras> ExtrasAsync(int id, CancellationToken cancellationToken = default)
    {
        const string query = "query ($id: Int) { Media(id: $id, type: ANIME) { streamingEpisodes { title thumbnail } " +
            "staff(perPage: 12, sort: RELEVANCE) { edges { role node { name { full } } } } } }";
        var (extras, _) = await SavedAsync($"extras:{id}", ExtrasLifetime, false, async () =>
        {
            var media = (await SendAsync<ExtrasResponse>(query, new { id }, cancellationToken))?.Data?.Media
                ?? throw new YomiException("AniList does not know this title.");
            var creators = (media.Staff?.Edges ?? [])
                .Where(edge => (edge.Role?.StartsWith("Original Creator", StringComparison.Ordinal) == true
                    || edge.Role?.StartsWith("Original Story", StringComparison.Ordinal) == true) && edge.Node?.Name?.Full is not null)
                .Select(edge => $"{edge.Node!.Name!.Full} ({edge.Role})")
                .ToList();
            return new AnimeExtras(
                Pictures.EarliestEpisodes((media.StreamingEpisodes ?? []).Select(episode => (episode.Title, episode.Thumbnail))),
                creators);
        });
        return extras;
    }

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

        var body = await SendAsync<Response>(query, variables, cancellationToken);

        var result = (body?.Data?.Page?.Media ?? []).Select(Map).ToList();
        cache.Set(key, (IReadOnlyList<AnimeInfo>)result, TimeSpan.FromMinutes(10));
        return result;
    }

    private async Task<T?> SendAsync<T>(string query, object variables, CancellationToken cancellationToken)
    {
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

            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            throw new YomiException($"Could not reach AniList: {ex.Message}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new YomiException("AniList did not answer in time.");
        }
    }

    // Answers are reused while fresh, and an old one is better than nothing when AniList cannot be reached.
    private async Task<(T Value, string? Warning)> SavedAsync<T>(string key, TimeSpan lifetime, bool refresh, Func<Task<T>> fetch)
        where T : class
    {
        var saved = cache.Get<Saved<T>>(key);
        if (saved is not null && !refresh && DateTimeOffset.UtcNow - saved.At < lifetime) return (saved.Value, null);
        try
        {
            var value = await fetch();
            cache.Set(key, new Saved<T>(value, DateTimeOffset.UtcNow), StaleLimit);
            return (value, null);
        }
        catch (YomiException ex) when (saved is not null)
        {
            return (saved.Value, $"Showing saved results. {ex.Message}");
        }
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
        Studios = media.Studios?.Nodes?.Select(studio => studio.Name).OfType<string>().ToList() ?? [],
        Popularity = media.Popularity,
        SiteUrl = media.SiteUrl?.StartsWith("https://anilist.co/", StringComparison.Ordinal) == true ? media.SiteUrl : null,
        TrailerSite = media.Trailer?.Site,
        TrailerId = media.Trailer?.Id,
        TrailerThumbnail = media.Trailer?.Thumbnail,
    };

    [GeneratedRegex(@"\s*<br\s*/?>\s*", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreakTag();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex AnyTag();

    [GeneratedRegex(@"[ \t]*\n[ \t]*(\n[ \t]*)+")]
    private static partial Regex ExtraBlankLines();

    private sealed record Response(Data? Data);

    private sealed record Data(PageData? Page);

    private sealed record PageData(List<Media>? Media, PageInfo? PageInfo);

    private sealed record PageInfo(bool HasNextPage);

    private sealed record Media(
        int Id, int? IdMal, Title? Title, Cover? CoverImage, string? BannerImage, string? Description, int? Episodes,
        Airing? NextAiringEpisode, string? Status, int? SeasonYear, FuzzyDate? StartDate, string? Format,
        int? AverageScore, List<string>? Genres, int? Popularity, string? SiteUrl, Trailer? Trailer, StudioList? Studios);

    private sealed record Trailer(string? Id, string? Site, string? Thumbnail);

    private sealed record StudioList(List<Studio>? Nodes);

    private sealed record Studio(string? Name);

    private sealed record ExtrasResponse(ExtrasData? Data);

    private sealed record ExtrasData(ExtrasMedia? Media);

    private sealed record ExtrasMedia(List<StreamingEpisode>? StreamingEpisodes, StaffList? Staff);

    private sealed record StreamingEpisode(string? Title, string? Thumbnail);

    private sealed record StaffList(List<StaffEdge>? Edges);

    private sealed record StaffEdge(string? Role, StaffNode? Node);

    private sealed record StaffNode(StaffName? Name);

    private sealed record StaffName(string? Full);

    private sealed record Saved<T>(T Value, DateTimeOffset At);

    private sealed record Title(string? Romaji, string? English, string? Native);

    private sealed record Cover(string? ExtraLarge, string? Large);

    private sealed record Airing(int Episode, long AiringAt);

    private sealed record FuzzyDate(int? Year);
}
