using System.Diagnostics.CodeAnalysis;
using MonoTorrent;
using MtClientEngine = MonoTorrent.Client.ClientEngine;
using MtManager = MonoTorrent.Client.TorrentManager;
using MtTorrentSettings = MonoTorrent.Client.TorrentSettings;

namespace YomiGui.Services.Torrents;

/// <summary>An <see cref="ITorrentEngine"/> backed by MonoTorrent's <c>ClientEngine</c>.</summary>
public sealed class MonoTorrentEngine : ITorrentEngine, IAsyncDisposable
{
    private readonly MtClientEngine _engine;
    private readonly HttpClient _http;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, MtManager> _managers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Stream> _streams = new(StringComparer.Ordinal);
    private readonly SettingsStore _settings;
    private readonly string _cacheDirectory;
    private readonly ILogger<MonoTorrentEngine> _logger;
    private YomiGui.Models.TorrentSettings _torrentSettings;

    /// <summary>Starts a MonoTorrent <c>ClientEngine</c> configured from the current settings.</summary>
    public MonoTorrentEngine(SettingsStore settings, AppPaths paths, HttpClient http, ILogger<MonoTorrentEngine> logger)
    {
        _http = http;
        _settings = settings;
        _logger = logger;
        _cacheDirectory = paths.TorrentStateDirectory;
        _torrentSettings = settings.Current.Torrent;
        Directory.CreateDirectory(_cacheDirectory);
        _engine = new MtClientEngine(EngineSettingsFactory.Create(_torrentSettings, _cacheDirectory));
        settings.Changed += OnSettingsChanged;
    }

    private void OnSettingsChanged()
    {
        YomiGui.Models.TorrentSettings next;
        lock (_gate)
        {
            next = _settings.Current.Torrent;
            if (next == _torrentSettings)
            {
                return;
            }

            _torrentSettings = next;
        }

        _ = ApplyPendingUpdateAsync(next);
    }

    private async Task ApplyPendingUpdateAsync(YomiGui.Models.TorrentSettings settings)
    {
        try
        {
            var engineSettings = EngineSettingsFactory.Create(settings, _cacheDirectory);
            await _engine.UpdateSettingsAsync(engineSettings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not apply torrent settings");
        }
    }

    /// <inheritdoc />
    public async Task<string> AddAsync(string source, string savePath, bool sequential, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(source);
        ArgumentException.ThrowIfNullOrEmpty(savePath);
        cancellationToken.ThrowIfCancellationRequested();

        YomiGui.Models.TorrentSettings current;
        lock (_gate)
        {
            current = _torrentSettings;
        }

        var torrentSettings = EngineSettingsFactory.CreateTorrentSettings(current);

        MtManager manager = source.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase)
            ? sequential
                ? await _engine.AddStreamingAsync(MagnetLink.Parse(source), savePath, torrentSettings)
                : await _engine.AddAsync(MagnetLink.Parse(source), savePath, torrentSettings)
            : await AddHttpAsync(source, savePath, sequential, torrentSettings, cancellationToken);

        var infoHash = manager.InfoHashes.V1OrV2.ToHex().ToLowerInvariant();
        lock (_gate)
        {
            _managers[infoHash] = manager;
        }

        try
        {
            await manager.StartAsync();
        }
        catch (Exception)
        {
            await _engine.RemoveAsync(manager, MonoTorrent.Client.RemoveMode.CacheDataOnly);
            throw;
        }

        return infoHash;
    }

    private async Task<MtManager> AddHttpAsync(
        string source,
        string savePath,
        bool sequential,
        MtTorrentSettings torrentSettings,
        CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(source, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException($"Source must be a magnet link or an http(s) .torrent URL: '{source}'", nameof(source));
        }

        byte[] bytes = await _http.GetByteArrayAsync(uri, cancellationToken);
        var torrent = Torrent.Load(bytes);

        return sequential
            ? await _engine.AddStreamingAsync(torrent, savePath, torrentSettings)
            : await _engine.AddAsync(torrent, savePath, torrentSettings);
    }

    /// <inheritdoc />
    public async Task PauseAsync(string infoHash, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var manager = Find(infoHash);
        await manager.PauseAsync();
    }

    /// <inheritdoc />
    public async Task ResumeAsync(string infoHash, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var manager = Find(infoHash);
        await manager.StartAsync();
    }

    /// <inheritdoc />
    public async Task StopAsync(string infoHash, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var manager = Find(infoHash);
        await manager.StopAsync();
    }

    /// <inheritdoc />
    public async Task RemoveAsync(string infoHash, bool deleteFiles, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var manager = Find(infoHash);
        await manager.StopAsync();
        await DisposeStreamAsync(infoHash);

        lock (_gate)
        {
            _managers.Remove(InfoHashOf(infoHash));
        }

        await _engine.RemoveAsync(manager, deleteFiles
            ? MonoTorrent.Client.RemoveMode.CacheDataAndDownloadedData
            : MonoTorrent.Client.RemoveMode.CacheDataOnly);
    }

    /// <inheritdoc />
    public TorrentStatus? GetStatus(string infoHash)
    {
        if (!TryFind(infoHash, out var manager))
        {
            return null;
        }

        var progress = manager.Progress / 100d;
        return new TorrentStatus(
            InfoHashOf(infoHash),
            manager.Torrent?.Name ?? manager.MagnetLink?.Name ?? string.Empty,
            TorrentStateMapper.Map(manager.State, manager.Progress),
            progress,
            manager.Monitor.DownloadRate,
            manager.Monitor.UploadRate,
            manager.OpenConnections,
            manager.Monitor.DataBytesReceived,
            manager.Monitor.DataBytesSent,
            manager.Error?.Exception.Message);
    }

    /// <inheritdoc />
    public async Task<int> MainFileIndexAsync(string infoHash, CancellationToken cancellationToken)
    {
        MtManager manager = Find(infoHash);
        await manager.WaitForMetadataAsync(cancellationToken);
        return manager.Files
            .Select((file, index) => (file, index))
            .OrderByDescending(entry => entry.file.Length)
            .First().index;
    }

    /// <inheritdoc />
    public async Task<TorrentFileStream?> TryOpenStreamAsync(string infoHash, int fileIndex, CancellationToken cancellationToken)
    {
        if (!TryFind(infoHash, out var manager))
        {
            return null;
        }

        await manager.WaitForMetadataAsync(cancellationToken);
        if (fileIndex < 0 || fileIndex >= manager.Files.Count || manager.StreamProvider is null)
        {
            return null;
        }

        // MonoTorrent hands out one stream per torrent; a player seeking opens a new one, so the old one goes first.
        await DisposeStreamAsync(infoHash);

        var file = manager.Files[fileIndex];
        Stream stream = await manager.StreamProvider.CreateStreamAsync(file, true, cancellationToken);
        lock (_gate)
        {
            _streams[InfoHashOf(infoHash)] = stream;
        }

        return new TorrentFileStream(stream, Path.GetFileName(file.Path));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _settings.Changed -= OnSettingsChanged;
        await _engine.StopAllAsync();

        List<Stream> streams;
        lock (_gate)
        {
            streams = [.. _streams.Values];
            _streams.Clear();
        }

        foreach (Stream stream in streams)
        {
            await stream.DisposeAsync();
        }

        _engine.Dispose();
    }

    /// <summary>Disposes and forgets the stream the engine is holding for <paramref name="infoHash"/>, if any.</summary>
    private async Task DisposeStreamAsync(string infoHash)
    {
        Stream? previous;
        lock (_gate)
        {
            _streams.Remove(InfoHashOf(infoHash), out previous);
        }

        if (previous is not null)
        {
            await previous.DisposeAsync();
        }
    }

    private MtManager Find(string infoHash)
    {
        if (!TryFind(infoHash, out var manager))
        {
            throw new KeyNotFoundException($"The engine does not hold torrent '{infoHash}'.");
        }

        return manager;
    }

    private bool TryFind(string infoHash, [MaybeNullWhen(false)] out MtManager manager)
    {
        ArgumentException.ThrowIfNullOrEmpty(infoHash);
        lock (_gate)
        {
            return _managers.TryGetValue(InfoHashOf(infoHash), out manager);
        }
    }

    private static string InfoHashOf(string infoHash) => infoHash.Trim().ToLowerInvariant();
}
