using YomiGui.Models;

namespace YomiGui.Services;

public sealed record WallpaperFile(string Path, string ContentType);

/// <summary>Per-section background images.</summary>
public sealed class WallpaperStore(SettingsStore settings, AppPaths paths)
{
    public const long MaxBytes = 12 * 1024 * 1024;

    public static readonly IReadOnlyList<string> Sections =
        ["dashboard", "anime", "history", "downloads", "settings", "backstage"];

    private static readonly Dictionary<string, string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
    };

    public WallpaperFile? Find(string section)
    {
        if (!Sections.Contains(section)) return null;
        if (!settings.Current.Theme.Wallpapers.TryGetValue(section, out var name)) return null;

        var path = Path.Combine(paths.WallpaperDirectory, Path.GetFileName(name));
        if (!File.Exists(path)) return null;
        var contentType = Extensions.FirstOrDefault(pair => path.EndsWith(pair.Value, StringComparison.Ordinal)).Key;
        return contentType is null ? null : new WallpaperFile(path, contentType);
    }

    /// <summary>Address of the section's wallpaper, or null when none is set.</summary>
    public string? Url(string section) =>
        Find(section) is { } file ? $"/wallpaper/{section}?v={File.GetLastWriteTimeUtc(file.Path).Ticks}" : null;

    public async Task SaveAsync(string section, Stream content, string contentType)
    {
        if (!Sections.Contains(section)) throw new YomiException("Unknown section.");
        if (!Extensions.TryGetValue(contentType, out var extension)) throw new YomiException("Use a JPG, PNG or WebP image.");

        Directory.CreateDirectory(paths.WallpaperDirectory);
        var name = section + extension;
        var temporary = Path.Combine(paths.WallpaperDirectory, name + ".tmp");
        try
        {
            await using (var output = File.Create(temporary))
            {
                await content.CopyToAsync(output);
            }

            DeleteFiles(section);
            File.Move(temporary, Path.Combine(paths.WallpaperDirectory, name), overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }

        settings.UpdateTheme(theme => theme with { Wallpapers = With(theme, section, name) });
    }

    public void Remove(string section)
    {
        if (!Sections.Contains(section)) return;
        DeleteFiles(section);
        settings.UpdateTheme(theme => theme with { Wallpapers = With(theme, section, null) });
    }

    private void DeleteFiles(string section)
    {
        foreach (var extension in Extensions.Values)
        {
            var path = Path.Combine(paths.WallpaperDirectory, section + extension);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static Dictionary<string, string> With(ThemeSettings theme, string section, string? name)
    {
        var next = new Dictionary<string, string>(theme.Wallpapers);
        if (name is null) next.Remove(section);
        else next[section] = name;
        return next;
    }
}
