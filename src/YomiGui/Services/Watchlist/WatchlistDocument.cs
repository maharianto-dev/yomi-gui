using YomiGui.Models;

namespace YomiGui.Services.Watchlist;

/// <summary>The on-disk shape of watchlist.json.</summary>
internal sealed record WatchlistDocument(IReadOnlyList<WatchlistEntry> Entries);
