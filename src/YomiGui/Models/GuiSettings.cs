namespace YomiGui.Models;

public sealed record GuiSettings
{
    public bool Onboarded { get; init; }

    /// <summary>The terminal launcher opens the browser when it starts.</summary>
    public bool LauncherOpensBrowser { get; init; } = true;

    public string Mode { get; init; } = "sub";
    public string Quality { get; init; } = "best";

    /// <summary>Which server the browser watches from; see Services/Provider/Servers.cs.</summary>
    public string Server { get; init; } = Services.Provider.Servers.Default;


    /// <summary>"browser" plays inside the web page, "external" launches a local player.</summary>
    public string PlayTarget { get; init; } = "browser";

    /// <summary>"auto", "mpv", "vlc", "syncplay" or "custom".</summary>
    public string ExternalPlayer { get; init; } = "auto";
    public string CustomPlayer { get; init; } = "";
    public string PlayerFlags { get; init; } = "";
    public bool SkipIntro { get; init; }
    public bool AutoNext { get; init; } = true;
    public string DownloadFolder { get; init; } = "";

    public TorrentSettings Torrent { get; init; } = new();

    public ThemeSettings Theme { get; init; } = new();
}

public sealed record ThemeSettings
{
    public string Accent { get; init; } = "#e8a30e";
    public bool AccentTextWhite { get; init; }
    public string TextColor { get; init; } = "#888888";
    public double SidebarOpacity { get; init; } = 1.0;
    public double SidebarBlur { get; init; }
    public double ContentOpacity { get; init; } = 1.0;
    public double ContentBlur { get; init; }
    public double CardOpacity { get; init; } = 1.0;
    public double CardBlur { get; init; }
    public string CardColor { get; init; } = "#121212";

    /// <summary>Section name to wallpaper file name.</summary>
    public IReadOnlyDictionary<string, string> Wallpapers { get; init; } = new Dictionary<string, string>();
}
