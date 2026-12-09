using System.Net;
using YomiGui.Models;
using MtEngineSettings = MonoTorrent.Client.EngineSettings;
using MtEngineSettingsBuilder = MonoTorrent.Client.EngineSettingsBuilder;
using MtTorrentSettings = MonoTorrent.Client.TorrentSettings;
using MtTorrentSettingsBuilder = MonoTorrent.Client.TorrentSettingsBuilder;

namespace YomiGui.Services.Torrents;

/// <summary>Builds MonoTorrent engine settings from the user's <see cref="TorrentSettings"/>.</summary>
internal static class EngineSettingsFactory
{
    /// <summary>Creates a snapshot of MonoTorrent engine settings for the given preferences.</summary>
    /// <param name="settings">The user's torrent preferences.</param>
    /// <param name="cacheDirectory">Directory for fast-resume files, magnet metadata, and the DHT cache.</param>
    internal static MtEngineSettings Create(TorrentSettings settings, string cacheDirectory)
    {
        var builder = new MtEngineSettingsBuilder
        {
            ListenEndPoints = new Dictionary<string, IPEndPoint>
            {
                ["ipv4"] = new IPEndPoint(IPAddress.Any, settings.Port),
            },
            DhtEndPoint = settings.Dht ? new IPEndPoint(IPAddress.Any, settings.Port) : null,
            MaximumDownloadRate = ToBytesPerSecond(settings.DownloadLimitKbps),
            MaximumUploadRate = ToBytesPerSecond(settings.UploadLimitKbps),
            CacheDirectory = cacheDirectory,
            AutoSaveLoadFastResume = true,
            AutoSaveLoadMagnetLinkMetadata = true,
            AutoSaveLoadDhtCache = true,
            AllowPortForwarding = false,
        };

        return builder.ToSettings();
    }

    /// <summary>Creates per-torrent settings for the given preferences.</summary>
    internal static MtTorrentSettings CreateTorrentSettings(TorrentSettings settings) =>
        new MtTorrentSettingsBuilder { AllowDht = settings.Dht }.ToSettings();

    /// <summary>Largest limit, in KB/s, that still fits the engine's int bytes-per-second.</summary>
    internal const int MaxRateKbps = 2_000_000;

    private static int ToBytesPerSecond(int kbps) => kbps == 0 ? 0 : checked(kbps * 1024);
}
