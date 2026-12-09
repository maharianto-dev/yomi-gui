using System.Text.RegularExpressions;

namespace YomiGui.Services.Feeds;

/// <summary>Reads the release group and resolution out of a nyaa release title.</summary>
public static partial class ReleaseTitle
{
    [GeneratedRegex(@"^\s*\[([^\]]+)\]")]
    private static partial Regex GroupRegex();

    [GeneratedRegex(@"(\d{3,4})p", RegexOptions.IgnoreCase)]
    private static partial Regex ResolutionRegex();

    /// <summary>Extracts the release group from the leading bracket of a release title.</summary>
    /// <param name="title">The release title as it appears on the indexer.</param>
    /// <returns>The group name, or <see langword="null"/> when the title has no leading bracket.</returns>
    public static string? Group(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var match = GroupRegex().Match(title);
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>Extracts the resolution from a release title.</summary>
    /// <param name="title">The release title as it appears on the indexer.</param>
    /// <returns>
    /// A lower-case resolution like <c>"1080p"</c>, or <see langword="null"/> when the title
    /// carries no resolution marker.
    /// </returns>
    public static string? Resolution(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        var match = ResolutionRegex().Match(title);
        if (match.Success)
        {
            return match.Groups[1].Value + "p";
        }

        var dimension = DimensionRegex().Match(title);
        return dimension.Success ? dimension.Groups[1].Value + "p" : null;
    }

    [GeneratedRegex(@"\d{3,4}x(720|1080)", RegexOptions.IgnoreCase)]
    private static partial Regex DimensionRegex();
}
