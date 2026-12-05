using YomiGui.Models;

namespace YomiGui.Services;

/// <summary>Optional programs the app hands work to.</summary>
public static class Tools
{
    public static IReadOnlyList<ToolStatus> Check() =>
    [
        Tool("mpv", "Local player", "mpv"),
        Tool("VLC", "Local player", "vlc"),
        Tool("Syncplay", "Watch with friends", "syncplay"),
        Tool("yt-dlp", "Downloads episodes", "yt-dlp"),
        Tool("ffmpeg", "Merges and downloads", "ffmpeg"),
        Tool("ani-skip", "Skips openings in mpv", "ani-skip"),
    ];

    private static ToolStatus Tool(string name, string purpose, string executable) =>
        new(name, purpose, ExecutableFinder.Find(executable));
}
