using System.Text.Json;
using YomiGui.Models;

namespace YomiGui.Services;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly AppPaths _paths;
    private readonly ILogger<SettingsStore> _logger;
    private readonly Lock _gate = new();
    private GuiSettings _current;

    public SettingsStore(AppPaths paths, ILogger<SettingsStore> logger)
    {
        _paths = paths;
        _logger = logger;
        _current = Load();

        if (_current.Torrent.Port == 0)
        {
            Update(s => s with { Torrent = s.Torrent with { Port = Random.Shared.Next(49152, 65536) } });
        }
    }

    public event Action? Changed;

    public GuiSettings Current
    {
        get { lock (_gate) { return _current; } }
    }

    public string DownloadFolder
    {
        get
        {
            var folder = Current.DownloadFolder;
            return string.IsNullOrWhiteSpace(folder) ? _paths.DefaultDownloadDirectory : _paths.ExpandUser(folder.Trim());
        }
    }

    public void Update(Func<GuiSettings, GuiSettings> change)
    {
        lock (_gate)
        {
            var next = change(_current);
            Directory.CreateDirectory(_paths.DataDirectory);
            AtomicFile.Write(_paths.SettingsFile, JsonSerializer.Serialize(next, JsonOptions));
            _current = next;
        }

        Changed?.Invoke();
    }

    public void UpdateTheme(Func<ThemeSettings, ThemeSettings> change) =>
        Update(settings => settings with { Theme = change(settings.Theme) });

    public void UpdateTorrent(Func<TorrentSettings, TorrentSettings> change) =>
        Update(settings => settings with { Torrent = change(settings.Torrent) });

    private GuiSettings Load()
    {
        try
        {
            if (File.Exists(_paths.SettingsFile))
            {
                return JsonSerializer.Deserialize<GuiSettings>(File.ReadAllText(_paths.SettingsFile)) ?? new GuiSettings();
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not read {File}; using defaults.", _paths.SettingsFile);
        }

        return new GuiSettings();
    }
}
