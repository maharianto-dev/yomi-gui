namespace YomiGui.Models;

public sealed record EpisodeRef(string AnimeId, string Title, string Episode)
{
    public string Label => $"{Title} · Episode {Episode}";
}

public sealed record PlaybackOptions(string Mode, string Quality);

public sealed record QualityLink(string Label, string Url);

public sealed record SubtitleTrack(string Label, string Url);

public sealed record StreamResolution(
    IReadOnlyList<QualityLink> Links,
    string SelectedUrl,
    string? SubtitleUrl,
    IReadOnlyList<SubtitleTrack> Tracks)
{
    public int MalId { get; init; }
}

public sealed record ToolStatus(string Name, string Purpose, string? Path)
{
    public bool Found => Path is not null;
}
