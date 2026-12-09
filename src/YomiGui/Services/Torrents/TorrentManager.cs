using YomiGui.Models;

namespace YomiGui.Services.Torrents;

/// <summary>Owns the user's torrent jobs: adding, pausing, resuming, removing, restoring and syncing them.</summary>
public sealed class TorrentManager(
    ITorrentEngine engine,
    TorrentStore store,
    SettingsStore settings,
    TimeProvider time,
    ILogger<TorrentManager> logger) : BackgroundService, ITorrentQueue
{
    private static readonly TimeSpan SyncInterval = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan WriteInterval = TimeSpan.FromSeconds(30);

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTimeOffset> _lastWrite = new(StringComparer.Ordinal);

    /// <summary>Raised after every command and every sync tick.</summary>
    public event Action? Changed;

    /// <summary>All known torrent jobs, newest first.</summary>
    public IReadOnlyList<TorrentJob> Jobs => store.All;

    /// <summary>The engine's view of <paramref name="infoHash"/>, or null when the engine does not hold it.</summary>
    public TorrentStatus? Status(string infoHash) => engine.GetStatus(infoHash);

    /// <summary>Adds a release as a normal download; throws when it has already been added.</summary>
    public Task<TorrentJob> AddDownloadAsync(Release release, Guid? feedId, CancellationToken cancellationToken) =>
        AddAsync(release, feedId, sequential: false, cancellationToken);

    /// <summary>Whether a release with this feed guid is already a torrent job.</summary>
    public bool Contains(string releaseGuid) => Jobs.Any(job => job.ReleaseGuid == releaseGuid);

    /// <summary>Adds a release for streaming, downloaded sequentially; throws when it has already been added.</summary>
    public Task<TorrentJob> AddStreamAsync(Release release, Guid? feedId, CancellationToken cancellationToken) =>
        AddAsync(release, feedId, sequential: true, cancellationToken);

    /// <summary>Pauses the torrent and records the new state.</summary>
    public async Task PauseAsync(string infoHash, CancellationToken cancellationToken)
    {
        await engine.PauseAsync(infoHash, cancellationToken);
        store.Update(infoHash, job => job with { State = TorrentState.Paused });
        Changed?.Invoke();
    }

    /// <summary>Resumes the torrent and records the new state.</summary>
    public async Task ResumeAsync(string infoHash, CancellationToken cancellationToken)
    {
        await engine.ResumeAsync(infoHash, cancellationToken);
        store.Update(infoHash, job => job with
        {
            State = job.Progress >= 1 ? TorrentState.Seeding : TorrentState.Downloading,
        });
        Changed?.Invoke();
    }

    /// <summary>
    /// Retries a failed job. When the engine no longer holds the torrent it is added again and the
    /// session byte counters are reset; otherwise the torrent is simply resumed.
    /// </summary>
    public async Task RetryAsync(string infoHash, CancellationToken cancellationToken)
    {
        TorrentJob job = store.Get(infoHash) ?? throw new KeyNotFoundException($"No torrent with info hash {infoHash}.");

        if (engine.GetStatus(infoHash) is null)
        {
            await engine.AddAsync(job.Source, job.SavePath, job.Sequential, cancellationToken);
            store.Update(infoHash, current => current with
            {
                State = TorrentState.Downloading,
                Error = null,
                SessionUploaded = 0,
                SessionDownloaded = 0,
            });
        }
        else
        {
            await engine.ResumeAsync(infoHash, cancellationToken);
            store.Update(infoHash, current => current with
            {
                State = TorrentState.Downloading,
                Error = null,
            });
        }

        Changed?.Invoke();
    }

    /// <summary>Removes the torrent, optionally deleting its files, and forgets the job.</summary>
    public async Task RemoveAsync(string infoHash, bool deleteFiles, CancellationToken cancellationToken)
    {
        if (engine.GetStatus(infoHash) is not null)
        {
            await engine.RemoveAsync(infoHash, deleteFiles, cancellationToken);
        }
        else if (deleteFiles && store.Get(infoHash) is TorrentJob job)
        {
            string target = Path.Combine(job.SavePath, job.Name);
            if (File.Exists(target))
            {
                File.Delete(target);
            }
            else if (Directory.Exists(target))
            {
                Directory.Delete(target, recursive: true);
            }
        }

        store.Remove(infoHash);
        _lastWrite.TryRemove(infoHash, out _);
        Changed?.Invoke();
    }

    /// <summary>Refreshes every job from the engine and enforces the seeding policy.</summary>
    public async Task SyncAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        TorrentSettings torrentSettings = settings.Current.Torrent;

        foreach (TorrentJob job in store.All)
        {
            if (store.Get(job.InfoHash) is null)
            {
                continue;
            }

            try
            {
                TorrentStatus? status = engine.GetStatus(job.InfoHash);
                if (status is null)
                {
                    continue;
                }

                TorrentJob updated = TorrentProgress.Apply(job, status, now);
                if (SeedingPolicy.ShouldStop(updated, torrentSettings, now))
                {
                    await engine.StopAsync(job.InfoHash, cancellationToken);
                    updated = updated with { State = TorrentState.Completed };
                }

                if (updated != job)
                {
                    bool significant = updated.State != job.State
                        || updated.Error != job.Error
                        || updated.SeedingSince != job.SeedingSince;
                    if (significant
                        || !_lastWrite.TryGetValue(job.InfoHash, out DateTimeOffset lastWrite)
                        || now - lastWrite >= WriteInterval)
                    {
                        store.Update(job.InfoHash, _ => updated);
                        _lastWrite[job.InfoHash] = now;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not sync torrent {InfoHash}", job.InfoHash);
            }
        }

        Changed?.Invoke();
    }

    /// <summary>Re-adds every job that is not completed to the engine at startup.</summary>
    public async Task RestoreAsync(CancellationToken cancellationToken)
    {
        foreach (TorrentJob job in store.All)
        {
            if (job.State is TorrentState.Completed)
            {
                continue;
            }

            try
            {
                store.Update(job.InfoHash, current => current with { SessionUploaded = 0, SessionDownloaded = 0 });
                await engine.AddAsync(job.Source, job.SavePath, job.Sequential, cancellationToken);
                if (job.State is TorrentState.Paused)
                {
                    await engine.PauseAsync(job.InfoHash, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not restore torrent {InfoHash}", job.InfoHash);
                store.Update(job.InfoHash, current => current with { State = TorrentState.Error, Error = ex.Message });
            }
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RestoreAsync(stoppingToken);

        using PeriodicTimer timer = new(SyncInterval, time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SyncAsync(stoppingToken);
        }
    }

    private async Task<TorrentJob> AddAsync(Release release, Guid? feedId, bool sequential, CancellationToken cancellationToken)
    {
        string source = release.Magnet ?? release.TorrentUrl ?? throw new ArgumentException("The release has no magnet or torrent URL.");

        if (store.All.Any(job => job.ReleaseGuid == release.Guid))
        {
            throw new InvalidOperationException("This release has already been added.");
        }

        string savePath = settings.DownloadFolder;
        string infoHash = await engine.AddAsync(source, savePath, sequential, cancellationToken);

        TorrentJob job = new()
        {
            InfoHash = infoHash,
            ReleaseGuid = release.Guid,
            FeedId = feedId,
            Name = release.Title,
            Source = source,
            SavePath = savePath,
            Sequential = sequential,
            State = TorrentState.Downloading,
            AddedAt = time.GetUtcNow(),
        };

        try
        {
            store.Add(job);
        }
        catch (Exception)
        {
            await engine.RemoveAsync(infoHash, deleteFiles: false, cancellationToken);
            throw;
        }

        Changed?.Invoke();
        return job;
    }
}
