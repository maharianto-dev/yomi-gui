using YomiGui.Models;

namespace YomiGui.Services.Feeds;

/// <summary>Picks the best release out of a candidate list.</summary>
public static class ReleasePicker
{
    /// <summary>
    /// Chooses the best release: releases from <paramref name="preferredGroup"/> first, then
    /// releases at <paramref name="preferredResolution"/>, then the most seeders, then the newest.
    /// </summary>
    /// <param name="releases">The candidate releases.</param>
    /// <param name="preferredGroup">The preferred release group, or <see langword="null"/> to ignore group.</param>
    /// <param name="preferredResolution">The preferred resolution, or <see langword="null"/> to ignore resolution.</param>
    /// <returns>The winning release, or <see langword="null"/> when <paramref name="releases"/> is empty.</returns>
    public static Release? Pick(IReadOnlyList<Release> releases, string? preferredGroup, string? preferredResolution)
    {
        ArgumentNullException.ThrowIfNull(releases);

        return releases.MaxBy(release => Rank(release, preferredGroup, preferredResolution));
    }

    private static (int Group, int Resolution, long Seeders, long PublishedTicks) Rank(
        Release release,
        string? preferredGroup,
        string? preferredResolution)
    {
        var group = preferredGroup is not null &&
                    string.Equals(ReleaseTitle.Group(release.Title), preferredGroup, StringComparison.OrdinalIgnoreCase)
            ? 1
            : 0;
        var resolution = preferredResolution is not null &&
                         string.Equals(ReleaseTitle.Resolution(release.Title), preferredResolution, StringComparison.OrdinalIgnoreCase)
            ? 1
            : 0;
        return (group, resolution, release.Seeders, release.PublishedAt.UtcTicks);
    }
}
