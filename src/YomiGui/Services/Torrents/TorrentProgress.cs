using YomiGui.Models;

namespace YomiGui.Services.Torrents;

/// <summary>Folds a fresh <see cref="TorrentStatus"/> from the engine into a stored <see cref="TorrentJob"/>.</summary>
internal static class TorrentProgress
{
    /// <summary>
    /// Returns <paramref name="job"/> with its progress, ratio, state, seeding start and error
    /// updated from <paramref name="status"/>.
    /// </summary>
    internal static TorrentJob Apply(TorrentJob job, TorrentStatus status, DateTimeOffset now)
    {
        double ratio = status.BytesDownloaded > 0
            ? (double)status.BytesUploaded / status.BytesDownloaded
            : job.Ratio;

        return job with
        {
            State = status.State,
            Progress = status.Progress,
            Ratio = ratio,
            SeedingSince = status.State is TorrentState.Seeding ? job.SeedingSince ?? now : job.SeedingSince,
            Error = status.Error,
            Name = string.IsNullOrEmpty(status.Name) ? job.Name : status.Name,
        };
    }
}
