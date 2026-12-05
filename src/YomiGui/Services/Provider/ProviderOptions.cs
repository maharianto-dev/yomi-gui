namespace YomiGui.Services.Provider;

/// <summary>Everything that changes when the provider changes, kept in one place.</summary>
public static class ProviderOptions
{
    public const string HttpClientName = "provider";
    public const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";

    public const string SiteUrl = "https://yomi.to";
    public const string PlayerUrl = "https://megaplay.buzz";
    public const string Referer = PlayerUrl + "/";

    public static string WatchPage(string animeId, string episode) => $"{SiteUrl}/watch/{animeId}/{episode}";
    public static string Embed(int malId, string episode, string mode) => $"{PlayerUrl}/stream/mal/{malId}/{episode}/{mode}";
    public static string Sources(string fileId) => $"{PlayerUrl}/stream/getSourcesNew?id={fileId}";

    // Values published by the provider's own player; ported from yomi-cli.
    public static ReadOnlySpan<byte> SourceKey =>
    [
        0x69, 0x3f, 0x4c, 0x4d, 0x54, 0x41, 0x78, 0x30, 0x51, 0x36, 0x2c, 0x3a, 0x7d, 0x35, 0x30, 0x55,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    public static ReadOnlySpan<byte> SourceIv =>
        [0x57, 0x30, 0x3b, 0x32, 0x37, 0x54, 0x6f, 0x61, 0x55, 0x70, 0x6c, 0x5f, 0x50, 0x25, 0x27, 0x63];

    public const string CdnTokenSecret = "MpCdnT0k3n!9f2K#xQ7vL5mR8wN1pY4s";
}
