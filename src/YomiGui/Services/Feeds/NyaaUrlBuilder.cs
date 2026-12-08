using YomiGui.Models;

namespace YomiGui.Services.Feeds;

/// <summary>Builds the Nyaa.si RSS search URLs a feed queries.</summary>
public static class NyaaUrlBuilder
{
    private const string BaseUrl = "https://nyaa.si/?page=rss";

    /// <summary>Builds an RSS search URL for the given query, language, group and resolution.</summary>
    /// <param name="query">The anime title to search for.</param>
    /// <param name="language">The dub/sub language, which selects the Nyaa category.</param>
    /// <param name="group">Optional fansub group, sent as a bracketed prefix.</param>
    /// <param name="resolution">Optional resolution, appended as a trailing word.</param>
    /// <returns>The search URL.</returns>
    /// <exception cref="ArgumentException"><paramref name="query"/> is blank.</exception>
    public static Uri Search(string query, FeedLanguage language, string? group, string? resolution)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException("A search query is required.", nameof(query));
        }

        var words = new List<string>(3);
        if (!string.IsNullOrWhiteSpace(group))
        {
            words.Add("[" + group.Trim() + "]");
        }

        words.Add(query.Trim());
        if (!string.IsNullOrWhiteSpace(resolution))
        {
            words.Add(resolution.Trim());
        }

        var q = Uri.EscapeDataString(string.Join(' ', words));
        return new Uri($"{BaseUrl}&q={q}&c={Category(language)}&f=0", UriKind.Absolute);
    }

    /// <summary>Builds the URL a feed polls, using its raw URL when one is set.</summary>
    /// <param name="feed">The feed to build the URL for.</param>
    /// <returns>The URL to poll.</returns>
    /// <exception cref="UriFormatException"><paramref name="feed"/>'s raw URL is not absolute.</exception>
    public static Uri For(Feed feed) => string.IsNullOrWhiteSpace(feed.RawUrl)
        ? Search(feed.Query, feed.Language, feed.Group, feed.Resolution)
        : new Uri(feed.RawUrl, UriKind.Absolute);

    private static string Category(FeedLanguage language) => language switch
    {
        FeedLanguage.English => "1_2",
        FeedLanguage.NonEnglish => "1_3",
        FeedLanguage.Raw => "1_4",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown feed language."),
    };
}
