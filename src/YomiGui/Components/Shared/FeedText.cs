using System.Globalization;
using YomiGui.Models;

namespace YomiGui.Components.Shared;

/// <summary>Human-friendly labels for feed values.</summary>
public static class FeedText
{
    /// <summary>Resolutions offered in the draft form, best first.</summary>
    public static readonly string[] Resolutions = ["1080p", "720p", "480p"];

    public static string Language(FeedLanguage language) => language switch
    {
        FeedLanguage.English => "English subs",
        FeedLanguage.NonEnglish => "Other languages",
        FeedLanguage.Raw => "Raw",
        _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown feed language."),
    };

    public static string Size(long bytes)
    {
        double size = bytes;
        string[] units = ["B", "KiB", "MiB", "GiB", "TiB"];
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return string.Format(CultureInfo.InvariantCulture, unit == 0 ? "{0:0} {1}" : "{0:0.0} {1}", size, units[unit]);
    }
}
