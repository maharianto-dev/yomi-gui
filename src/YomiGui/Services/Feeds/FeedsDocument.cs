using YomiGui.Models;

namespace YomiGui.Services.Feeds;

/// <summary>The contents of feeds.json.</summary>
internal sealed record FeedsDocument(IReadOnlyList<Feed> Feeds);
