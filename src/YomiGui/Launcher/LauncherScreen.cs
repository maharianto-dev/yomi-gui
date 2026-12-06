using System.Globalization;
using YomiGui.Services;

namespace YomiGui.Launcher;

public sealed record LauncherState
{
    public required string Address { get; init; }
    public required string DataFolder { get; init; }
    public required string DownloadFolder { get; init; }
    public TimeSpan Uptime { get; init; }
    public string History { get; init; } = "Nothing watched yet";
    public ExternalPlayback? Playback { get; init; }
    public IReadOnlyList<DownloadJob> Downloads { get; init; } = [];
    public IReadOnlyList<string> Log { get; init; } = [];
    public int Problems { get; init; }
    public bool ShowLog { get; init; }
    public bool OpensBrowser { get; init; }
    public bool PasswordSet { get; init; }
    public bool PasswordReset { get; init; }
    public string? Notice { get; init; }
    public string Accent { get; init; } = ColorTheme.Gold;
}

/// <summary>Draws the launcher. It only turns a state into lines, so it can be tested without a terminal.</summary>
public sealed class LauncherScreen(bool color)
{
    private const string Blue = "#2b5cff";
    private const string White = "#f2f2f2";
    private const string Grey = "#8a8a8a";
    private const string Green = "#4caf50";
    private const string Red = "#f44336";

    private static readonly (string Yo, string Mi)[] Banner =
    [
        ("██    ██  ██████  ", "███    ███ ██"),
        (" ██  ██  ██    ██ ", "████  ████ ██"),
        ("  ████   ██    ██ ", "██ ████ ██ ██"),
        ("   ██    ██    ██ ", "██  ██  ██ ██"),
        ("   ██     ██████  ", "██      ██ ██"),
    ];

    public IReadOnlyList<string> Render(LauncherState state, int width, int height)
    {
        var inner = Math.Clamp(width - 7, 24, 74);
        var accent = ColorTheme.Sanitize(state.Accent, ColorTheme.Gold);
        var lines = new List<string> { "" };

        if (height >= 26 && width >= 40)
        {
            lines.AddRange(Banner.Select(row => "  " + Paint(row.Yo, White) + Paint(row.Mi, Blue)));
        }
        else
        {
            lines.Add("  " + Paint("Yo", White, bold: true) + Paint("mi", Blue, bold: true));
        }

        lines.Add("  " + Paint(TerminalText.Fit("SEARCH. WATCH. AUTONOMY.", inner - 6), accent) + Paint($"v{AppInfo.Version}".PadLeft(10), Grey));
        lines.Add("");

        var server = new List<string>
        {
            Paint("● ", Green) + Paint(TerminalText.Fit("Running", inner - 16), White, bold: true)
                + Paint($"up {(int)state.Uptime.TotalHours:00}:{state.Uptime:mm\\:ss}".PadLeft(14), Grey),
            Row("Address", state.Address, accent, inner),
            Row("Sign-in", state.PasswordSet ? "Password set" : state.PasswordReset ? "Reset: press O to choose a new password" : "Off, this computer only", White, inner),
            Row("History", state.History, White, inner),
            Row("Saves to", state.DownloadFolder, White, inner),
            Row("Data", state.DataFolder, Grey, inner),
        };
        Box(lines, "SERVER", server, inner, accent);
        Box(lines, "ACTIVITY", Activity(state, inner, accent), inner, accent);

        if (state.ShowLog)
        {
            var room = Math.Clamp(height - lines.Count - 6, 3, 10);
            var entries = state.Log.TakeLast(room)
                .Select(line => Paint(TerminalText.Fit(line, inner), line.Contains(" fail ") ? Red : Grey)).ToList();
            Box(lines, "LOG", entries.Count == 0 ? [Paint(TerminalText.Fit("No warnings or errors.", inner), Grey)] : entries, inner, accent);
        }

        if (state.Notice is not null) lines.Add("  " + Paint(TerminalText.Fit(state.Notice, inner + 4), accent, bold: true));

        var keys = new List<(string Key, string Label)>
        {
            ("O", "Open browser"),
            ("D", "Downloads folder"),
            ("L", state.Problems > 0 ? $"Log ({state.Problems})" : "Log"),
            ("A", $"Open at start: {(state.OpensBrowser ? "on" : "off")}"),
        };
        if (state.PasswordSet) keys.Add(("R", "Reset password"));
        if (state.Playback is { IsActive: true }) keys.Add(("S", "Stop player"));
        keys.Add(("Q", "Quit"));
        lines.AddRange(KeyRows(keys, inner + 4, accent));

        // When the window is short the key help must stay visible, so lines are dropped from the top.
        var limit = Math.Max(height - 1, 1);
        return lines.Count <= limit ? lines : lines.Skip(lines.Count - limit).ToList();
    }

    private List<string> Activity(LauncherState state, int inner, string accent)
    {
        var lines = new List<string>();
        if (state.Playback is { } playback)
        {
            var mark = playback.State == PlayerState.Failed ? Paint("✖ ", Red) : Paint("▶ ", accent);
            lines.Add(mark + Paint(TerminalText.Fit(playback.Episode.Label, inner - 2), White));
            lines.Add("  " + Paint(TerminalText.Fit(playback.Message, inner - 2), Grey));
        }

        var active = state.Downloads.Where(job => job.IsActive).ToList();
        foreach (var job in active.Take(3))
        {
            lines.Add(Paint("⭳ ", accent) + Paint(TerminalText.Fit(job.Episode.Label, inner - 2), White));
            if (job.State == DownloadState.Running && job.Percent is { } percent)
            {
                var bar = Math.Max(inner - 8, 10);
                var filled = (int)Math.Round(Math.Clamp(percent, 0, 100) / 100 * bar);
                lines.Add("  " + Paint(new string('█', filled), accent) + Paint(new string('░', bar - filled), Grey)
                    + Paint(percent.ToString("0", CultureInfo.InvariantCulture).PadLeft(5) + "%", White));
            }

            lines.Add("  " + Paint(TerminalText.Fit(job.Detail, inner - 2), Grey));
        }

        if (active.Count > 3) lines.Add(Paint(TerminalText.Fit($"  and {active.Count - 3} more in the queue", inner), Grey));

        var done = state.Downloads.Count(job => job.State == DownloadState.Completed);
        var failed = state.Downloads.Count(job => job.State == DownloadState.Failed);
        if (done + failed > 0) lines.Add(Paint(TerminalText.Fit($"{done} saved, {failed} failed this session", inner), failed > 0 ? Red : Green));
        if (lines.Count == 0) lines.Add(Paint(TerminalText.Fit("Quiet. Browse in the web page.", inner), Grey));
        return lines;
    }

    private string Row(string label, string value, string valueColor, int inner) =>
        Paint(TerminalText.Fit(label, 10), Grey) + Paint(TerminalText.Fit(value, inner - 10), valueColor);

    private void Box(List<string> lines, string title, IReadOnlyList<string> content, int inner, string accent)
    {
        lines.Add("  " + Paint("╭─ ", accent) + Paint(title, accent, bold: true) + Paint(" " + new string('─', Math.Max(inner - title.Length - 1, 0)) + "╮", accent));
        lines.AddRange(content.Select(line => "  " + Paint("│ ", accent) + line + Paint(" │", accent)));
        lines.Add("  " + Paint("╰" + new string('─', inner + 2) + "╯", accent));
    }

    private IEnumerable<string> KeyRows(IReadOnlyList<(string Key, string Label)> keys, int width, string accent)
    {
        var row = "";
        var used = 0;
        foreach (var (key, label) in keys)
        {
            var length = label.Length + 7;
            if (used > 0 && used + length > width)
            {
                yield return "  " + row;
                (row, used) = ("", 0);
            }

            row += Paint($"[{key}] ", accent, bold: true) + Paint(label, Grey) + "   ";
            used += length;
        }

        yield return "  " + row;
    }

    private string Paint(string text, string hex, bool bold = false)
    {
        if (!color) return text;
        var rgb = ColorTheme.ToRgb(hex).Replace(", ", ";");
        return $"\u001b[{(bold ? "1;" : "")}38;2;{rgb}m{text}\u001b[0m";
    }
}
