using System.Text.RegularExpressions;
using YomiGui.Models;

namespace YomiGui.Services.Feeds;

/// <summary>Keeps only the releases of the season a search query asks for.</summary>
public static partial class SeasonFilter
{
    [GeneratedRegex(@"\s+(?:Season|S)\s*0?(\d{1,2})$", RegexOptions.IgnoreCase)]
    private static partial Regex QuerySeasonRegex();

    [GeneratedRegex(@"\s+(\d{1,2})(?:st|nd|rd|th)\s+Season$", RegexOptions.IgnoreCase)]
    private static partial Regex QueryOrdinalSeasonRegex();

    [GeneratedRegex(@"(?<!\bNo\.?)\s+(\d{1,2})$", RegexOptions.IgnoreCase)]
    private static partial Regex QueryTrailingNumberRegex();

    [GeneratedRegex(@"\bS(\d{1,2})(?=E\d|\b)", RegexOptions.IgnoreCase)]
    private static partial Regex ReleaseSeasonShortRegex();

    [GeneratedRegex(@"\bSeason\s*0?(\d{1,2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex ReleaseSeasonWordRegex();

    [GeneratedRegex(@"\b(\d{1,2})(?:st|nd|rd|th)\s+Season\b", RegexOptions.IgnoreCase)]
    private static partial Regex ReleaseOrdinalSeasonRegex();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex NonWordCharRegex();

    [GeneratedRegex(@"[:_.]")]
    private static partial Regex SeparatorRegex();

    /// <summary>Splits a query into its base title and season.</summary>
    /// <param name="query">The search query, for example "Cyberpunk: Edgerunners 2".</param>
    /// <returns>The base title and the season named in the query; the season defaults to 1.</returns>
    public static (string BaseTitle, int Season) ParseQuery(string query)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        var trimmed = query.Trim();

        var season = QuerySeasonRegex().Match(trimmed);
        if (season.Success)
        {
            return (TrimBase(QuerySeasonRegex().Replace(trimmed, string.Empty)), int.Parse(season.Groups[1].Value));
        }

        var ordinal = QueryOrdinalSeasonRegex().Match(trimmed);
        if (ordinal.Success)
        {
            return (TrimBase(QueryOrdinalSeasonRegex().Replace(trimmed, string.Empty)), int.Parse(ordinal.Groups[1].Value));
        }

        var trailing = QueryTrailingNumberRegex().Match(trimmed);
        if (trailing.Success)
        {
            return (TrimBase(QueryTrailingNumberRegex().Replace(trimmed, string.Empty)), int.Parse(trailing.Groups[1].Value));
        }

        return (trimmed, 1);
    }

    /// <summary>Reads the season named in a release title.</summary>
    /// <param name="title">The release title as it appears on the indexer.</param>
    /// <param name="baseTitle">The query's base title, used to recognise title-number releases.</param>
    /// <returns>The season number, or <see langword="null"/> when the title names no season.</returns>
    public static int? ReleaseSeason(string title, string baseTitle)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(baseTitle);

        var matches = new[]
        {
            ReleaseSeasonShortRegex().Match(title),
            ReleaseSeasonWordRegex().Match(title),
            ReleaseOrdinalSeasonRegex().Match(title),
        };
        foreach (var match in matches)
        {
            if (match.Success)
            {
                return int.Parse(match.Groups[1].Value);
            }
        }

        return TitleNumberSeason(title, baseTitle);
    }

    /// <summary>Filters a release list down to the releases of the query's season.</summary>
    /// <param name="query">The search query the releases belong to.</param>
    /// <param name="releases">The releases to filter.</param>
    /// <returns>The releases whose season equals the query's season, plus unseasoned releases when the query names season 1.</returns>
    public static IReadOnlyList<Release> Apply(string query, IReadOnlyList<Release> releases)
    {
        ArgumentNullException.ThrowIfNull(releases);

        var (baseTitle, season) = ParseQuery(query);
        return [
            .. releases.Where(release => ReleaseSeason(release.Title, baseTitle) is { } releaseSeason
                ? releaseSeason == season
                : season == 1),
        ];
    }

    private static int? TitleNumberSeason(string title, string baseTitle)
    {
        var words = NonWordCharRegex().Split(baseTitle).Where(word => word.Length > 0);
        var pattern = string.Join(@"[\s:\-]*", words.Select(Regex.Escape)) + @"\s+(\d{1,2})(?![\dp])";

        var normalized = SeparatorRegex().Replace(title, " ");
        var match = new Regex(pattern, RegexOptions.IgnoreCase).Match(normalized);
        return match.Success ? int.Parse(match.Groups[1].Value) : null;
    }

    private static string TrimBase(string baseTitle)
    {
        return baseTitle.Trim().TrimEnd(' ', '-', ':').Trim();
    }
}
