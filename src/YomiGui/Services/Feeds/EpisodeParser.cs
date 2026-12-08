using System.Text.RegularExpressions;

namespace YomiGui.Services.Feeds;

/// <summary>Reads the episode number out of a release title.</summary>
public static partial class EpisodeParser
{
    [GeneratedRegex(@"S\d{1,2}E(\d{1,4})", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonEpisodeRegex();

    [GeneratedRegex(@"\s-\s(?:E|EP)?(\d{1,4})\s*(?:-|~|—)\s*\d{1,4}")]
    private static partial Regex RangeRegex();

    [GeneratedRegex(@"\s-\s(?:E|EP)?(\d{1,4})(?:v\d)?(?=[\s\[\(.]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex EpisodeRegex();

    /// <summary>Extracts the single episode number from a release title.</summary>
    /// <param name="title">The release title as it appears on the indexer.</param>
    /// <returns>The episode number, or <see langword="null"/> for batches, ranges and untitled releases.</returns>
    public static int? Parse(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var seasonEpisode = SeasonEpisodeRegex().Match(title);
        if (seasonEpisode.Success)
        {
            return int.Parse(seasonEpisode.Groups[1].Value);
        }

        if (RangeRegex().IsMatch(title))
        {
            return null;
        }

        var matches = EpisodeRegex().Matches(title).ToArray();
        return matches.Length == 0 ? null : int.Parse(matches[^1].Groups[1].Value);
    }
}
