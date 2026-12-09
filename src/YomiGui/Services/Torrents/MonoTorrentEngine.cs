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
        lock (_gate)
        {
            _torrentSettings = _settings.Current.Torrent;
        }

        _ = ApplyPendingUpdateAsync();
    }

    private async Task ApplyPendingUpdateAsync()
    {
        try
        {
            var next = EngineSettingsFactory.Create(_torrentSettings, _cacheDirectory);
            await _engine.UpdateSettingsAsync(next);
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

        var torrentSettings = EngineSettingsFactory.CreateTorrentSettings(_torrentSettings);

        MtManager manager = source.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase)
            ? sequential
                ? await _engine.AddStreamingAsync(MagnetLink.Parse(source), savePath, torrentSettings)
                : await _engine.AddAsync(MagnetLink.Parse(source), savePath, torrentSettings)
            : await AddHttpAsync(source, savePath, sequential, torrentSettings, cancellationToken);

        await manager.StartAsync();

        var infoHash = manager.InfoHashes.V1OrV2.ToHex().ToLowerInvariant();
        lock (_gate)
        {
            _managers[infoHash] = manager;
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
        var manager = Find(infoHash);
        await manager.PauseAsync();
    }

    /// <inheritdoc />
    public async Task ResumeAsync(string infoHash, CancellationToken cancellationToken)
    {
        var manager = Find(infoHash);
        await manager.StartAsync();
    }

    /// <inheritdoc />
    public async Task StopAsync(string infoHash, CancellationToken cancellationToken)
    {
        var manager = Find(infoHash);
        await manager.StopAsync();
    }

    /// <inheritdoc />
    public async Task RemoveAsync(string infoHash, bool deleteFiles, CancellationToken cancellationToken)
    {
        var manager = Find(infoHash);
        await manager.StopAsync();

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
    public async ValueTask DisposeAsync()
    {
        await _engine.StopAllAsync();
        _engine.Dispose();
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
