using YomiGui.Models;

namespace YomiGui.Services.Torrents;

/// <summary>Decides when a seeding torrent should be stopped.</summary>
public static class SeedingPolicy
{
    /// <summary>
    /// Returns true when the job is seeding and has reached the configured
    /// share ratio or seed duration; false otherwise.
    /// </summary>
    public static bool ShouldStop(TorrentJob job, TorrentSettings settings, DateTimeOffset now)
    {
        if (job.State is not TorrentState.Seeding)
        {
            return false;
        }

        if (job.Ratio >= settings.SeedRatio)
        {
            return true;
        }

        return job.SeedingSince is not null
            && now - job.SeedingSince.Value >= TimeSpan.FromHours(settings.SeedHours);
    }
}
