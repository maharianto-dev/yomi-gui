using System.Globalization;
using System.Text.RegularExpressions;

namespace YomiGui.Services;

public sealed record AccentPalette(string Base, string Bright, string Dark, string Hover, string Glow, string Subtle, string Text, string Rgb);

/// <summary>Accent palette generation, following the Autonomuse accent colour system.</summary>
public static partial class ColorTheme
{
    public const string Gold = "#e8a30e";

    public static AccentPalette Generate(string? hex, bool textWhite)
    {
        var accent = Sanitize(hex, Gold);
        var (r, g, b) = Parse(accent);
        var rgb = $"{r}, {g}, {b}";
        var gold = accent == Gold;

        return new AccentPalette(
            accent,
            gold ? "#d4af37" : Scale(r, g, b, 1.2),
            gold ? "#b8860b" : Scale(r, g, b, 0.7),
            gold ? "#ffb82e" : Scale(r, g, b, 1.1),
            $"rgba({rgb}, 0.15)",
            $"rgba({rgb}, 0.05)",
            textWhite ? "#ffffff" : "#000000",
            rgb);
    }

    /// <summary>Returns the value only when it is a plain #rrggbb colour; it ends up inside a style block.</summary>
    public static string Sanitize(string? hex, string fallback) =>
        hex is not null && HexColor().IsMatch(hex) ? hex.ToLowerInvariant() : fallback;

    public static string ToRgb(string hex)
    {
        var (r, g, b) = Parse(Sanitize(hex, "#121212"));
        return $"{r}, {g}, {b}";
    }

    private static (int R, int G, int B) Parse(string hex) => (
        int.Parse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
        int.Parse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
        int.Parse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));

    private static string Scale(int r, int g, int b, double factor)
    {
        return $"#{Channel(r):x2}{Channel(g):x2}{Channel(b):x2}";
        int Channel(int value) => Math.Clamp((int)(value * factor), 0, 255);
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();
}
