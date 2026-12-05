using System.Globalization;
using System.Text;

namespace YomiGui.Services;

/// <summary>History ids have the form "title-slug-123", ending in the AniList id, as in yomi-cli.</summary>
public static class AnimeId
{
    public static string Create(string title, int aniListId)
    {
        var slug = new StringBuilder(title.Length);
        foreach (var c in title)
        {
            if (char.IsAsciiLetterOrDigit(c)) slug.Append(char.ToLowerInvariant(c));
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }

        return string.Create(CultureInfo.InvariantCulture, $"{slug.ToString().TrimEnd('-')}-{aniListId}");
    }

    public static bool TryGetAniListId(string animeId, out int aniListId)
    {
        var dash = animeId.LastIndexOf('-');
        aniListId = 0;
        return dash >= 0
            && int.TryParse(animeId.AsSpan(dash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out aniListId);
    }
}
