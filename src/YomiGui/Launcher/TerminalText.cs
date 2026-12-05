using System.Globalization;
using System.Text;

namespace YomiGui.Launcher;

/// <summary>Width-aware text for the terminal.</summary>
public static class TerminalText
{
    /// <summary>Drops control characters, so a title can never send escape sequences to the terminal.</summary>
    public static string Clean(string text) => new(text.Where(c => !char.IsControl(c)).ToArray());

    public static int Width(string text)
    {
        var width = 0;
        foreach (var rune in text.EnumerateRunes()) width += Width(rune);
        return width;
    }

    /// <summary>Shortens or pads to exactly <paramref name="width"/> columns.</summary>
    public static string Fit(string text, int width)
    {
        text = Clean(text);
        var total = Width(text);
        if (total <= width) return text + new string(' ', width - total);

        var result = new StringBuilder();
        var used = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (used + Width(rune) > width - 1) break;
            result.Append(rune);
            used += Width(rune);
        }

        return width <= 0 ? "" : result.Append('…').Append(' ', width - used - 1).ToString();
    }

    private static int Width(Rune rune)
    {
        if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format) return 0;
        var c = rune.Value;
        var wide = c is >= 0x1100 and <= 0x115F or >= 0x2E80 and <= 0xA4CF or >= 0xAC00 and <= 0xD7A3 or >= 0xF900 and <= 0xFAFF
            or >= 0xFE30 and <= 0xFE4F or >= 0xFF00 and <= 0xFF60 or >= 0xFFE0 and <= 0xFFE6 or >= 0x1F300 and <= 0x1FAFF
            or >= 0x20000 and <= 0x3FFFD;
        return wide ? 2 : 1;
    }
}
