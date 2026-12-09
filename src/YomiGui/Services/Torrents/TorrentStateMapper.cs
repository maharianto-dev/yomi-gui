using YomiGui.Models;
using MtState = MonoTorrent.Client.TorrentState;

namespace YomiGui.Services.Torrents;

/// <summary>Translates MonoTorrent's engine states into <see cref="TorrentState"/>.</summary>
internal static class TorrentStateMapper
{
    /// <summary>Maps a MonoTorrent state plus progress (0..100) to the app's lifecycle state.</summary>
    internal static TorrentState Map(MtState state, double progress) => state switch
    {
        MtState.Downloading or MtState.Metadata or MtState.FetchingHashes or MtState.Hashing or MtState.Starting => TorrentState.Downloading,
        MtState.Seeding => TorrentState.Seeding,
        MtState.Paused or MtState.HashingPaused => TorrentState.Paused,
        MtState.Error => TorrentState.Error,
        MtState.Stopped or MtState.Stopping => progress >= 100 ? TorrentState.Completed : TorrentState.Paused,
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Unknown MonoTorrent state."),
    };
}
