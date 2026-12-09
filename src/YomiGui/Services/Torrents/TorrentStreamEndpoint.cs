using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.StaticFiles;

namespace YomiGui.Services.Torrents;

/// <summary>
/// Serves a torrent's file over HTTP with range support, so a player can seek. Players hold no cookie,
/// so the sign-in gate lets these through; the per-run key below is what keeps strangers out.
/// </summary>
public static class TorrentStreamEndpoint
{
    /// <summary>The path prefix every torrent stream link starts with.</summary>
    public const string Prefix = "/torrent-stream";

    private static readonly FileExtensionContentTypeProvider ContentTypes = new();

    private const string Matroska = "video/x-matroska";

    /// <summary>Path (with key) a local player opens, relative to the app's loopback base address.</summary>
    public static string PathFor(string infoHash, int fileIndex, TorrentStreamKey key) =>
        $"{Prefix}/{Uri.EscapeDataString(infoHash)}/{fileIndex}?key={key.Value}";

    /// <summary>Answers GETs for a torrent file, range requests included.</summary>
    public static void MapTorrentStream(this IEndpointRouteBuilder routes) =>
        routes.MapGet(Prefix + "/{infoHash}/{fileIndex:int}", StreamAsync);

    private static async Task<Results<NotFound, FileStreamHttpResult>> StreamAsync(
        string infoHash,
        int fileIndex,
        string? key,
        TorrentStreamKey streamKey,
        ITorrentEngine engine,
        CancellationToken cancellationToken)
    {
        // Without the per-run key this is a 404: the gate waved the request through, the key decides who it was for.
        if (!streamKey.Matches(key)) return TypedResults.NotFound();

        var file = await engine.TryOpenStreamAsync(infoHash, fileIndex, cancellationToken);
        if (file is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Stream(file.Stream, ContentTypeFor(file.FileName), enableRangeProcessing: true);
    }

    private static string ContentTypeFor(string fileName) =>
        ContentTypes.TryGetContentType(fileName, out var type)
            ? type
            : Path.GetExtension(fileName).Equals(".mkv", StringComparison.OrdinalIgnoreCase)
                ? Matroska
                : "application/octet-stream";
}
