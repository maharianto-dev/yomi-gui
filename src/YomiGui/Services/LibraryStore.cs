using System.Globalization;
using YomiGui.Models;

namespace YomiGui.Services;

/// <summary>Watch history, subtitle choice and playback log.</summary>
public sealed class LibraryStore
{
    private readonly AppPaths _paths;
    private readonly Lock _gate = new();

    public LibraryStore(AppPaths paths)
    {
        _paths = paths;
        Import();
    }

    public event Action? Changed;

    /// <summary>History in file order; newly watched series are appended at the end.</summary>
    public IReadOnlyList<HistoryEntry> ReadHistory()
    {
        lock (_gate)
        {
            return ReadLines(_paths.HistoryFile).Select(Parse).OfType<HistoryEntry>().ToList();
        }
    }

    public HistoryEntry? FindHistory(int aniListId) => ReadHistory().LastOrDefault(entry => entry.AniListId == aniListId);

    public void Record(EpisodeRef episode)
    {
        var title = episode.Title.ReplaceLineEndings(" ").Replace('\t', ' ');
        var line = $"{episode.Episode}\t{episode.AnimeId}\t{title}";
        lock (_gate)
        {
            var lines = ReadLines(_paths.HistoryFile).ToList();
            var index = lines.FindIndex(existing => Parse(existing)?.AnimeId == episode.AnimeId);
            if (index < 0) lines.Add(line);
            else lines[index] = line;
            WriteHistory(lines);

            var stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            File.AppendAllText(_paths.PlaybackLogFile, $"{stamp}  {title} · Episode {episode.Episode}\n");
        }

        Changed?.Invoke();
    }

    public void Remove(string animeId)
    {
        lock (_gate)
        {
            WriteHistory(ReadLines(_paths.HistoryFile).Where(line => Parse(line)?.AnimeId != animeId).ToList());
        }

        Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_gate) { WriteHistory([]); }
        Changed?.Invoke();
    }

    public string ReadLog(int lines = 60)
    {
        lock (_gate)
        {
            var entries = ReadLines(_paths.PlaybackLogFile).TakeLast(lines).ToList();
            return entries.Count == 0 ? "No entries." : string.Join('\n', entries);
        }
    }

    public SubtitleSettings Subtitles
    {
        get
        {
            var enabled = true;
            var language = "English";
            lock (_gate)
            {
                foreach (var line in ReadLines(_paths.SubtitleFile))
                {
                    if (line is "enabled=0" or "enabled=1") enabled = line.EndsWith('1');
                    else if (line.StartsWith("language=", StringComparison.Ordinal) && line.Length > 9) language = line[9..];
                }
            }

            return new SubtitleSettings(enabled, language);
        }
    }

    public void SaveSubtitles(SubtitleSettings settings)
    {
        var language = settings.Language.ReplaceLineEndings(" ").Trim();
        if (language.Length == 0) language = "English";

        lock (_gate)
        {
            Directory.CreateDirectory(_paths.DataDirectory);
            AtomicFile.Write(_paths.SubtitleFile, $"enabled={(settings.Enabled ? 1 : 0)}\nlanguage={language}\n");
        }

        Changed?.Invoke();
    }

    // First start only: carry on from an existing yomi-cli history. Its files are never written.
    private void Import()
    {
        if (File.Exists(_paths.HistoryFile)) return;
        try
        {
            Directory.CreateDirectory(_paths.DataDirectory);
            var history = Path.Combine(_paths.YomiCliDirectory, "yomi-hsts");
            if (File.Exists(history)) File.Copy(history, _paths.HistoryFile);
            var subtitles = Path.Combine(_paths.YomiCliDirectory, "settings");
            if (File.Exists(subtitles) && !File.Exists(_paths.SubtitleFile)) File.Copy(subtitles, _paths.SubtitleFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Starting with an empty history is acceptable.
        }
    }

    private void WriteHistory(IReadOnlyList<string> lines)
    {
        Directory.CreateDirectory(_paths.DataDirectory);
        AtomicFile.Write(_paths.HistoryFile, string.Concat(lines.Select(line => line + "\n")));
    }

    private static HistoryEntry? Parse(string line)
    {
        var parts = line.Split('\t', 3);
        return parts.Length == 3 && parts[1].Length > 0 ? new HistoryEntry(parts[0], parts[1], parts[2]) : null;
    }

    private static IReadOnlyList<string> ReadLines(string file) =>
        File.Exists(file) ? File.ReadAllLines(file).Where(line => line.Length > 0).ToList() : [];
}
