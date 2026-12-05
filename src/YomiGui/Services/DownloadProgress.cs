using System.Globalization;
using System.Text.RegularExpressions;

namespace YomiGui.Services;

public sealed partial record DownloadProgress(double Percent, string? Size, string? Speed, string? Eta)
{
    /// <summary>Reads a yt-dlp progress line.</summary>
    public static DownloadProgress? Parse(string line)
    {
        var match = YtDlpProgress().Match(line);
        if (!match.Success) return null;

        var percent = double.Parse(match.Groups["percent"].Value, CultureInfo.InvariantCulture);
        return new DownloadProgress(
            Math.Clamp(percent, 0, 100),
            Optional(match.Groups["size"]),
            Optional(match.Groups["speed"]),
            Optional(match.Groups["eta"]));

        static string? Optional(Group group) =>
            group.Success && !group.Value.StartsWith("Unknown", StringComparison.Ordinal) ? group.Value : null;
    }

    [GeneratedRegex(@"^\[download\]\s+(?<percent>\d+(\.\d+)?)%(\s+of\s+~?\s*(?<size>\S+))?(.*?\s+at\s+(?<speed>Unknown\s+\S+|\S+))?(\s+ETA\s+(?<eta>\S+))?")]
    private static partial Regex YtDlpProgress();
}
