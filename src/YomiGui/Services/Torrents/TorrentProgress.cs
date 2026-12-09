using YomiGui.Models;

namespace YomiGui.Services.Torrents;

/// <summary>Folds a fresh <see cref="TorrentStatus"/> from the engine into a stored <see cref="TorrentJob"/>.</summary>
internal static class TorrentProgress
{
    /// <summary>
    /// Returns <paramref name="job"/> with its progress, ratio, state, seeding start and error
    /// updated from <paramref name="status"/>. Engine byte counters restart at zero each session, so
    /// only the part of the counters beyond the ones already seen this session is added to the totals.
    /// </summary>
    internal static TorrentJob Apply(TorrentJob job, TorrentStatus status, DateTimeOffset now)
    {
        long upDelta = status.BytesUploaded >= job.SessionUploaded
            ? status.BytesUploaded - job.SessionUploaded
            : status.BytesUploaded;
        long downDelta = status.BytesDownloaded >= job.SessionDownloaded
            ? status.BytesDownloaded - job.SessionDownloaded
            : status.BytesDownloaded;

        long totalUp = job.TotalUploaded + upDelta;
        long totalDown = job.TotalDownloaded + downDelta;
        double ratio = totalDown > 0 ? (double)totalUp / totalDown : 0;

        return job with
        {
            State = status.State,
            Progress = status.Progress,
            Ratio = ratio,
            TotalUploaded = totalUp,
            TotalDownloaded = totalDown,
            SessionUploaded = status.BytesUploaded,
            SessionDownloaded = status.BytesDownloaded,
            SeedingSince = status.State is TorrentState.Seeding ? job.SeedingSince ?? now : job.SeedingSince,
            Error = status.Error,
            Name = string.IsNullOrEmpty(status.Name) ? job.Name : status.Name,
        };
    }
}
