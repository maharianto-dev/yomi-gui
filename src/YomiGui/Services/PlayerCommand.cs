using YomiGui.Models;
using YomiGui.Services.Provider;

namespace YomiGui.Services;

public enum PlayerKind
{
    Mpv,
    Vlc,
    Iina,
    Syncplay,
    Other,
}

/// <summary>A local player: the program, any fixed leading arguments, and the dialect its options use.</summary>
public sealed record LocalPlayer(string Program, IReadOnlyList<string> Prefix, PlayerKind Kind)
{
    private const string FlatpakMpv = "io.mpv.Mpv";

    public static LocalPlayer Locate(GuiSettings settings, AppPaths paths) => settings.ExternalPlayer switch
    {
        "mpv" => Mpv(paths) ?? throw Missing("mpv"),
        "vlc" => Vlc() ?? throw Missing("VLC"),
        "syncplay" => Syncplay() ?? throw Missing("Syncplay"),
        "custom" when !string.IsNullOrWhiteSpace(settings.CustomPlayer) => Custom(settings.CustomPlayer),
        _ => Iina() ?? Mpv(paths) ?? Vlc() ?? throw new YomiException("No player found. Install mpv or VLC, or set a custom command."),
    };

    public static LocalPlayer Custom(string command)
    {
        // A path with spaces may be given as is.
        var parts = File.Exists(command.Trim()) ? [command.Trim()] : CommandLine.Split(command);
        var text = command.ToLowerInvariant();
        var kind = text.Contains("syncplay") ? PlayerKind.Syncplay
            : text.Contains("iina") ? PlayerKind.Iina
            : text.Contains("mpv") ? PlayerKind.Mpv
            : text.Contains("vlc") ? PlayerKind.Vlc
            : PlayerKind.Other;
        var program = File.Exists(parts[0]) ? parts[0] : ExecutableFinder.Find(parts[0]) ?? throw Missing(parts[0]);
        return new LocalPlayer(program, parts.Skip(1).ToList(), kind);
    }

    /// <summary>Arguments for one episode. VLC takes the subtitle as a local file; the others take an address.</summary>
    public IReadOnlyList<string> Arguments(string video, string? subtitle, string title, IEnumerable<string> flags)
    {
        var arguments = new List<string>(Prefix);
        if (Kind == PlayerKind.Iina) arguments.AddRange(["--no-stdin", "--keep-running"]);
        arguments.AddRange(flags);
        if (subtitle is not null) arguments.Add($"--sub-file={subtitle}");

        switch (Kind)
        {
            case PlayerKind.Mpv:
                arguments.AddRange([$"--http-header-fields=Referer: {ProviderOptions.Referer}", $"--force-media-title={title}", video]);
                break;
            case PlayerKind.Iina:
                arguments.AddRange([$"--mpv-force-media-title={title}", video]);
                break;
            case PlayerKind.Vlc:
                arguments.AddRange([$"--http-referrer={ProviderOptions.Referer}", "--play-and-exit", $"--meta-title={title}", video]);
                break;
            case PlayerKind.Syncplay:
                arguments.AddRange([video, "--", $"--force-media-title={title}"]);
                break;
            default:
                arguments.Add(video);
                break;
        }

        return arguments;
    }

    private static LocalPlayer? Mpv(AppPaths paths)
    {
        if (ExecutableFinder.Find("mpv") is { } mpv) return new LocalPlayer(mpv, [], PlayerKind.Mpv);

        string[] flatpakInstalls =
            [Path.Combine(paths.Home, ".local/share/flatpak/app", FlatpakMpv), Path.Combine("/var/lib/flatpak/app", FlatpakMpv)];
        return ExecutableFinder.Find("flatpak") is { } flatpak && flatpakInstalls.Any(Directory.Exists)
            ? new LocalPlayer(flatpak, ["run", FlatpakMpv], PlayerKind.Mpv)
            : null;
    }

    private static LocalPlayer? Vlc() =>
        (ExecutableFinder.Find("vlc") ?? Installed(@"VideoLAN\VLC\vlc.exe", "/Applications/VLC.app/Contents/MacOS/VLC")) is { } vlc
            ? new LocalPlayer(vlc, [], PlayerKind.Vlc)
            : null;

    private static LocalPlayer? Syncplay() =>
        (ExecutableFinder.Find("syncplay") ?? Installed(@"Syncplay\Syncplay.exe", "/Applications/Syncplay.app/Contents/MacOS/syncplay")) is { } path
            ? new LocalPlayer(path, [], PlayerKind.Syncplay)
            : null;

    private static LocalPlayer? Iina() =>
        OperatingSystem.IsMacOS()
        && (ExecutableFinder.Find("iina") ?? Installed("", "/Applications/IINA.app/Contents/MacOS/iina-cli")) is { } path
            ? new LocalPlayer(path, [], PlayerKind.Iina)
            : null;

    private static string? Installed(string windowsPath, string macPath)
    {
        if (OperatingSystem.IsMacOS()) return File.Exists(macPath) ? macPath : null;
        if (!OperatingSystem.IsWindows()) return null;
        return new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }
            .Select(folder => Path.Combine(Environment.GetFolderPath(folder), windowsPath))
            .FirstOrDefault(File.Exists);
    }

    private static YomiException Missing(string name) => new($"{name} was not found on this system.");
}
