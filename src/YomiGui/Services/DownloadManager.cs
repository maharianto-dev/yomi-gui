using System.Threading.Channels;
using YomiGui.Models;
using YomiGui.Services.Provider;
using YomiGui.Services.Streaming;

namespace YomiGui.Services;

public enum DownloadState
{
    Queued,
    Running,
    Completed,
    Failed,
    Cancelled,
}

public sealed record DownloadJob(Guid Id, EpisodeRef Episode, PlaybackOptions Options, string Folder)
{
    public DownloadState State { get; init; } = DownloadState.Queued;
    public double? Percent { get; init; }
    public string Detail { get; init; } = "Waiting in queue";
    public string? FilePath { get; init; }

    public bool IsActive => State is DownloadState.Queued or DownloadState.Running;
}

/// <summary>Downloads episodes one at a time.</summary>
public sealed class DownloadManager(
    StreamResolver resolver,
    StreamRelay relay,
    LibraryStore library,
    ILogger<DownloadManager> logger) : BackgroundService
{
    private readonly Channel<Guid> _queue = Channel.CreateUnbounded<Guid>();
    private readonly List<DownloadJob> _jobs = [];
    private readonly Lock _gate = new();
    private (Guid Id, CancellationTokenSource Source)? _running;

    public event Action? Changed;

    public IReadOnlyList<DownloadJob> Jobs
    {
        get { lock (_gate) { return _jobs.ToList(); } }
    }

    /// <summary>Queues episodes and returns how many were new.</summary>
    public int Enqueue(IEnumerable<EpisodeRef> episodes, PlaybackOptions options, string folder)
    {
        var added = new List<DownloadJob>();
        lock (_gate)
        {
            foreach (var episode in episodes)
            {
                var duplicate = _jobs.Any(job => job.IsActive && job.Episode == episode && job.Options == options);
                if (duplicate) continue;
                var job = new DownloadJob(Guid.NewGuid(), episode, options, folder);
                _jobs.Add(job);
                added.Add(job);
            }
        }

        foreach (var job in added) _queue.Writer.TryWrite(job.Id);
        if (added.Count > 0) Changed?.Invoke();
        return added.Count;
    }

    public void Cancel(Guid id)
    {
        lock (_gate)
        {
            if (_running is { } running && running.Id == id)
            {
                running.Source.Cancel();
                return;
            }

            var index = _jobs.FindIndex(job => job.Id == id && job.State == DownloadState.Queued);
            if (index < 0) return;
            _jobs[index] = _jobs[index] with { State = DownloadState.Cancelled, Detail = "Cancelled" };
        }

        Changed?.Invoke();
    }

    public void Retry(Guid id)
    {
        lock (_gate)
        {
            var index = _jobs.FindIndex(job => job.Id == id && !job.IsActive);
            if (index < 0) return;
            _jobs[index] = _jobs[index] with { State = DownloadState.Queued, Percent = null, Detail = "Waiting in queue" };
        }

        _queue.Writer.TryWrite(id);
        Changed?.Invoke();
    }

    public void ClearFinished()
    {
        lock (_gate) { _jobs.RemoveAll(job => !job.IsActive); }
        Changed?.Invoke();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var id in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                await RunAsync(id, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    private async Task RunAsync(Guid id, CancellationToken stoppingToken)
    {
        DownloadJob job;
        using var source = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        lock (_gate)
        {
            var found = _jobs.FirstOrDefault(candidate => candidate.Id == id);
            if (found is not { State: DownloadState.Queued }) return;
            job = found;
            _running = (id, source);
        }

        Apply(id, j => j with { State = DownloadState.Running, Detail = "Resolving stream..." });

        string? file = null;
        var existedBefore = false;
        var lastNotice = DateTime.MinValue;
        try
        {
            var stream = await resolver.ResolveAsync(job.Episode, job.Options, source.Token);
            Directory.CreateDirectory(job.Folder);
            file = Path.GetFullPath(Path.Combine(job.Folder, Downloader.FileName(job.Episode.Title, job.Episode.Episode)));
            existedBefore = File.Exists(file);
            Apply(id, j => j with { FilePath = file });

            // The downloaders rebuild timestamps themselves, and fetch segments out of order.
            var session = relay.Open(rebaseTimestamps: false);
            try
            {
                await Downloader.SaveAsync(relay.Address(session, stream.SelectedUrl), file, line =>
                {
                    if (DownloadProgress.Parse(line) is { } progress)
                    {
                        if (progress.Percent < 100 && DateTime.UtcNow - lastNotice < TimeSpan.FromMilliseconds(300)) return;
                        lastNotice = DateTime.UtcNow;
                        Apply(id, j => j with { Percent = progress.Percent, Detail = Describe(progress) });
                    }
                    else if (line.StartsWith("frame=", StringComparison.Ordinal) || line.StartsWith("size=", StringComparison.Ordinal))
                    {
                        if (DateTime.UtcNow - lastNotice < TimeSpan.FromSeconds(1)) return;
                        lastNotice = DateTime.UtcNow;
                        Apply(id, j => j with { Percent = null, Detail = "Saving with ffmpeg · " + line.Trim() });
                    }
                }, source.Token);
            }
            finally
            {
                relay.Close(session.Token);
            }

            if (!File.Exists(file) || new FileInfo(file).Length == 0)
            {
                throw new YomiException("The downloader finished without writing a file.");
            }

            library.Record(job.Episode);
            Apply(id, j => j with { State = DownloadState.Completed, Percent = 100, Detail = "Saved" });
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            RemovePartialFiles(file, existedBefore);
            Apply(id, j => j with { State = DownloadState.Cancelled, Percent = null, Detail = "Cancelled" });
        }
        catch (Exception ex)
        {
            if (ex is not YomiException) logger.LogError(ex, "Download failed for {Episode}", job.Episode.Label);
            Apply(id, j => j with { State = DownloadState.Failed, Detail = ex.Message });
        }
        finally
        {
            lock (_gate) { _running = null; }
        }
    }

    private static string Describe(DownloadProgress progress)
    {
        var parts = new List<string>();
        if (progress.Size is not null) parts.Add(progress.Size);
        if (progress.Speed is not null) parts.Add(progress.Speed);
        if (progress.Eta is not null) parts.Add($"ETA {progress.Eta}");
        return parts.Count > 0 ? string.Join(" · ", parts) : "Downloading...";
    }

    private void RemovePartialFiles(string? file, bool existedBefore)
    {
        if (file is null || Path.GetDirectoryName(file) is not { } directory || !Directory.Exists(directory)) return;

        var prefix = Path.GetFileName(file) + ".";
        try
        {
            foreach (var candidate in Directory.EnumerateFiles(directory))
            {
                var name = Path.GetFileName(candidate);
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                var suffix = name[prefix.Length..];
                if (suffix.StartsWith("part", StringComparison.Ordinal) || suffix == "ytdl") File.Delete(candidate);
            }

            // ffmpeg writes straight to the final name, so a file created by this job is incomplete.
            if (!existedBefore && File.Exists(file)) File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not remove partial files for {File}", file);
        }
    }

    private void Apply(Guid id, Func<DownloadJob, DownloadJob> change)
    {
        lock (_gate)
        {
            var index = _jobs.FindIndex(job => job.Id == id);
            if (index < 0) return;
            _jobs[index] = change(_jobs[index]);
        }

        Changed?.Invoke();
    }
}
