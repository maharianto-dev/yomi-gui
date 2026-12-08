namespace YomiGui.Models;

/// <summary>A single notification stored in the notification center.</summary>
public sealed record Notification
{
    public required Guid Id { get; init; }
    public required NotificationKind Kind { get; init; }
    public required string Title { get; init; }
    public string? Body { get; init; }

    /// <summary>App-relative path the notification links to, e.g. "anime/42".</summary>
    public string? Link { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ReadAt { get; init; }
}
