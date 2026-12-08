namespace YomiGui.Services;

public sealed class AppPaths
{
    public AppPaths() : this(Environment.GetEnvironmentVariable)
    {
    }

    public AppPaths(Func<string, string?> env)
    {
        Home = NonEmpty(env("HOME")) ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var configRoot = NonEmpty(env("XDG_CONFIG_HOME"))
            ?? (OperatingSystem.IsWindows() ? NonEmpty(env("APPDATA")) : null)
            ?? Path.Combine(Home, ".config");
        DataDirectory = NonEmpty(env("YOMI_GUI_CONFIG_DIR")) ?? Path.Combine(configRoot, "yomi-gui");

        var stateRoot = NonEmpty(env("XDG_STATE_HOME")) ?? Path.Combine(Home, ".local", "state");
        YomiCliDirectory = NonEmpty(env("YOMI_CLI_HIST_DIR")) ?? Path.Combine(stateRoot, "yomi-cli");

        DefaultDownloadDirectory = Path.Combine(Home, "Videos", "Yomi");
    }

    public string Home { get; }
    public string DataDirectory { get; }
    public string DefaultDownloadDirectory { get; }

    /// <summary>Only read once, to bring over the history of an existing yomi-cli installation.</summary>
    public string YomiCliDirectory { get; }

    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public string SignInFile => Path.Combine(DataDirectory, "signin.json");
    public string SignInResetFile => Path.Combine(DataDirectory, "signin.reset");
    public string WallpaperDirectory => Path.Combine(DataDirectory, "wallpapers");
    public string HistoryFile => Path.Combine(DataDirectory, "history.tsv");
    public string SubtitleFile => Path.Combine(DataDirectory, "subtitles");
    public string PlaybackLogFile => Path.Combine(DataDirectory, "playback.log");
    public string WatchlistFile => Path.Combine(DataDirectory, "watchlist.json");
    public string FeedsFile => Path.Combine(DataDirectory, "feeds.json");
    public string TorrentsFile => Path.Combine(DataDirectory, "torrents.json");
    public string NotificationsFile => Path.Combine(DataDirectory, "notifications.json");
    public string TorrentStateDirectory => Path.Combine(DataDirectory, "torrent-state");

    public string ExpandUser(string path) =>
        path == "~" ? Home : path.StartsWith("~/", StringComparison.Ordinal) ? Path.Combine(Home, path[2..]) : path;

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
