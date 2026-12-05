using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using YomiGui.Models;

namespace YomiGui.Services.Provider;

/// <summary>Resolves an episode through MegaPlay to its HLS variants and subtitle tracks.</summary>
public sealed partial class ProviderClient(IHttpClientFactory clients)
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(15);

    public async Task<(IReadOnlyList<QualityLink> Links, IReadOnlyList<SubtitleTrack> Tracks)> FetchAsync(
        string animeId, int malId, string episode, string mode, CancellationToken cancellationToken)
    {
        var embed = ProviderOptions.Embed(malId, episode, mode);
        var page = await GetAsync(embed, ProviderOptions.WatchPage(animeId, episode), cancellationToken);
        var file = FileTitle().Match(page);
        if (!file.Success) throw new YomiException($"No sources found for {mode}.");

        var sourceJson = await GetAsync(ProviderOptions.Sources(file.Groups[1].Value), embed, cancellationToken);
        var (master, tracks) = ParseSources(sourceJson);
        master = SourceCrypto.Sign(master, DateTimeOffset.UtcNow);

        var playlist = await GetAsync(master, ProviderOptions.Referer, cancellationToken);
        return (ParseVariants(playlist, master), tracks);
    }

    public static (string Playlist, IReadOnlyList<SubtitleTrack> Tracks) ParseSources(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            var tracks = new List<SubtitleTrack>();
            if (root.TryGetProperty("tracks", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var track in list.EnumerateArray())
                {
                    if (Text(track, "file") is not { } url) continue;
                    if (!CaptionKind().IsMatch(Text(track, "kind") ?? "captions")) continue;
                    tracks.Add(new SubtitleTrack(Text(track, "label") ?? "English", url));
                }
            }

            string? playlist = null;
            if (root.TryGetProperty("sources", out var sources))
            {
                if (sources.ValueKind == JsonValueKind.Object) playlist = Text(sources, "file");
                else if (sources.ValueKind == JsonValueKind.Array && sources.GetArrayLength() > 0) playlist = Text(sources[0], "file");
            }
            else
            {
                playlist = Text(root, "file");
            }

            if (playlist is null && Text(root, "enc") is { } encoded)
            {
                using var decrypted = JsonDocument.Parse(SourceCrypto.Decrypt(encoded));
                playlist = Text(decrypted.RootElement, "file");
            }

            return playlist is null
                ? throw new YomiException("The provider returned no playable source.")
                : (playlist, tracks);
        }
        catch (JsonException)
        {
            throw new YomiException("The provider's source response could not be read.");
        }
    }

    /// <summary>Variants of a master playlist, highest first. A playlist without variants is one link.</summary>
    public static IReadOnlyList<QualityLink> ParseVariants(string playlist, string playlistUrl)
    {
        var lines = playlist.ReplaceLineEndings("\n").Split('\n');
        var variants = new List<(int Height, string Url)>();
        for (var i = 0; i + 1 < lines.Length; i++)
        {
            if (!lines[i].StartsWith("#EXT-X-STREAM-INF", StringComparison.Ordinal)) continue;
            var resolution = Resolution().Match(lines[i]);
            var next = lines[i + 1].Trim();
            if (!resolution.Success || next.Length == 0 || next.StartsWith('#')) continue;
            variants.Add((int.Parse(resolution.Groups[1].Value, CultureInfo.InvariantCulture),
                new Uri(new Uri(playlistUrl), next).AbsoluteUri));
        }

        return variants.Count == 0
            ? [new QualityLink("best", playlistUrl)]
            : variants.OrderByDescending(v => v.Height).Select(v => new QualityLink($"{v.Height}p", v.Url)).ToList();
    }

    /// <summary>Picks a link for "best", "worst" or a height, falling back to the best one.</summary>
    public static QualityLink SelectQuality(IReadOnlyList<QualityLink> links, string quality) => quality switch
    {
        "best" => links[0],
        "worst" => links[^1],
        _ => links.FirstOrDefault(link => link.Label.Contains(quality, StringComparison.OrdinalIgnoreCase)) ?? links[0],
    };

    /// <summary>The preferred language, otherwise English, otherwise the first track.</summary>
    public static SubtitleTrack? SelectSubtitle(IReadOnlyList<SubtitleTrack> tracks, SubtitleSettings settings) =>
        !settings.Enabled
            ? null
            : tracks.FirstOrDefault(t => t.Label == settings.Language)
              ?? tracks.FirstOrDefault(t => t.Label == "English")
              ?? tracks.FirstOrDefault(t => t.Label.StartsWith("English", StringComparison.Ordinal))
              ?? tracks.FirstOrDefault();

    private async Task<string> GetAsync(string url, string referer, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);
        var host = new Uri(url).Host;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Referrer = new Uri(referer);
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            using var response = await clients.CreateClient(ProviderOptions.HttpClientName).SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw new YomiException($"Request failed: HTTP {(int)response.StatusCode} from {host}.");
            }

            return await response.Content.ReadAsStringAsync(timeout.Token);
        }
        catch (HttpRequestException ex)
        {
            throw new YomiException($"Connection error with {host}: {ex.Message}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new YomiException($"{host} did not answer in time.");
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    [GeneratedRegex(@"<title>File (\d+) - MegaPlay</title>")]
    private static partial Regex FileTitle();

    [GeneratedRegex("caption|subtitle", RegexOptions.IgnoreCase)]
    private static partial Regex CaptionKind();

    [GeneratedRegex(@"RESOLUTION=\d+x(\d+)")]
    private static partial Regex Resolution();
}
