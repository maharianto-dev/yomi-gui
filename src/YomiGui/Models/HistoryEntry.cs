using YomiGui.Services;

namespace YomiGui.Models;

/// <summary>One history line: episode, anime id and title, separated by tabs (the yomi-cli format).</summary>
public sealed record HistoryEntry(string Episode, string AnimeId, string Title)
{
    public int? AniListId => Services.AnimeId.TryGetAniListId(AnimeId, out var id) ? id : null;

    public int? EpisodeNumber => int.TryParse(Episode, out var number) ? number : null;
}

public sealed record SubtitleSettings(bool Enabled, string Language);
