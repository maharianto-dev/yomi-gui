using System.Globalization;
using YomiGui.Models;

namespace YomiGui.Components.Shared;

/// <summary>Human-friendly labels for torrent values.</summary>
internal static class TorrentText
{
    /// <summary>Formats a transfer rate as a short binary-unit string such as "1.5 MB/s".</summary>
    /// <param name="bytesPerSecond">Rate in bytes per second.</param>
    public static string Speed(long bytesPerSecond)
    {
        double size = bytesPerSecond;
        string[] units = ["B/s", "KB/s", "MB/s", "GB/s", "TB/s"];
        var unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }

        return string.Format(CultureInfo.InvariantCulture, unit == 0 ? "{0:0} {1}" : "{0:0.0} {1}", size, units[unit]);
    }

    /// <summary>The pill style class for a torrent state.</summary>
    /// <param name="state">The torrent lifecycle state.</param>
    public static string Badge(TorrentState state) => state switch
    {
        TorrentState.Completed => "ready",
        TorrentState.Error => "missing",
        TorrentState.Paused => "warning",
        TorrentState.Downloading => "accent",
        TorrentState.Seeding => "accent",
        TorrentState.Queued => "",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown torrent state."),
    };

    /// <summary>Formats a 0-to-1 progress value as a whole percentage.</summary>
    /// <param name="progress">Completion as a fraction from 0 to 1.</param>
    public static string Percent(double progress) =>
        string.Format(CultureInfo.InvariantCulture, "{0:0}%", progress * 100);
}
