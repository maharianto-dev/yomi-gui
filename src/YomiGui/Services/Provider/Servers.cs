namespace YomiGui.Services.Provider;

/// <summary>
/// A way to watch in the browser. The direct server plays in Yomi's own player; the others are the
/// provider's own players shown in a frame, with their own controls and subtitle rendering.
/// </summary>
public sealed record WatchServer(string Id, string Name, Func<int, int, int, string, string>? Embed)
{
    public bool IsDirect => Embed is null;

    /// <summary>What sets the server apart, shown beside its name.</summary>
    public string? Note { get; init; }
}

/// <summary>
/// Players offered by Yomi.to, with its address formats. Every framed player is sandboxed, so only those
/// that work with pop-ups blocked are listed: ani.pm and MegaPlay's own player refuse that, and TryEmbed
/// and NontonGo did not play when framed by this app.
/// </summary>
public static class Servers
{
    public const string Direct = "direct";
    public const string Default = "aniembed";
    private const string Positioned = "positioned subtitles";

    // Arguments: AniList id, MAL id, episode, "sub" or "dub".
    public static readonly IReadOnlyList<WatchServer> All =
    [
        new(Default, "AniEmbed", (id, _, ep, mode) => $"https://aniembed.se/e/{id}/{ep}?lang={mode}&autoplay=1&hasPrev=0&hasNext=0")
        {
            Note = Positioned,
        },
        new(Direct, "Yomi Player", null),
        new("flixera", "Flixera", (_, mal, ep, mode) => $"https://flixera.co/embed/mal/{mal}/{ep}/{mode}?autoplay=1") { Note = Positioned },
        new("cinextream", "CineXtream", (id, _, ep, mode) => $"https://cinextream.cc/api/embed/anime/{mode}/{id}/{ep}"),
    ];

    /// <summary>A saved server that no longer exists falls back to the default.</summary>
    public static WatchServer Find(string? id) =>
        All.FirstOrDefault(server => server.Id == id) ?? All.First(server => server.Id == Default);

    public static string EmbedUrl(WatchServer server, int aniListId, int? malId, int episode, string mode) =>
        server.Embed?.Invoke(aniListId, malId is > 0 ? malId.Value : aniListId, episode, mode == "dub" ? "dub" : "sub")
        ?? throw new InvalidOperationException("The direct server has no embed address.");
}
