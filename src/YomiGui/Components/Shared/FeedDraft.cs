using YomiGui.Models;
using YomiGui.Services.Feeds;

namespace YomiGui.Components.Shared;

/// <summary>Editable copy of a feed's search settings, shared by the add dialog and the edit page.</summary>
public sealed class FeedDraft
{
    public string Query { get; set; } = string.Empty;

    public FeedLanguage Language { get; set; } = FeedLanguage.English;

    public string? Group { get; set; }

    public string? Resolution { get; set; }

    public string? RawUrl { get; set; }

    public bool AutoDownload { get; set; }

    /// <summary>The blanked-out group, or null when the user left it empty.</summary>
    public string? CleanGroup => Clean(Group);

    /// <summary>The blanked-out resolution, or null when the user left it empty.</summary>
    public string? CleanResolution => Clean(Resolution);

    /// <summary>The blanked-out raw URL, or null when the user left it empty.</summary>
    public string? CleanRawUrl => Clean(RawUrl);

    /// <summary>The blanked-out query, or null when the user left it empty.</summary>
    public string? CleanQuery => Clean(Query);

    /// <summary>Builds the indexer URL the draft points at, preferring the raw URL when set.</summary>
    public Uri ToUrl() =>
        CleanRawUrl is { } raw
            ? new Uri(raw, UriKind.Absolute)
            : NyaaUrlBuilder.Search(Query, Language, CleanGroup, CleanResolution);

    /// <summary>Copies an existing feed into an editable draft.</summary>
    public static FeedDraft From(Feed feed) => new()
    {
        Query = feed.Query,
        Language = feed.Language,
        Group = feed.Group,
        Resolution = feed.Resolution,
        RawUrl = feed.RawUrl,
        AutoDownload = feed.AutoDownload,
    };

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
