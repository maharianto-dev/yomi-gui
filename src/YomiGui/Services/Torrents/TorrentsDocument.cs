using YomiGui.Models;

namespace YomiGui.Services.Torrents;

/// <summary>The contents of torrents.json.</summary>
internal sealed record TorrentsDocument(IReadOnlyList<TorrentJob> Jobs);
