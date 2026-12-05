using System.Diagnostics;
using System.Text;
using YomiGui.Services.Provider;

namespace YomiGui.Services;

/// <summary>Saves a stream with yt-dlp, falling back to ffmpeg.</summary>
public static class Downloader
{
    public static string FileName(string title, string episode)
    {
        var name = new StringBuilder();
        foreach (var c in title)
        {
            // A percent sign is a yt-dlp template; the others are not allowed in file names everywhere.
            if (c == '%') name.Append(" percent");
            else if (char.IsControl(c) || "/\\:*?\"<>|".Contains(c)) name.Append('-');
            else name.Append(c);
        }

        var safe = name.ToString().Trim().TrimStart('.');
        if (safe.Length > 150) safe = safe[..150].TrimEnd();
        return $"{safe} Episode {episode}.mp4";
    }

    public static async Task SaveAsync(string address, string file, Action<string> onLine, CancellationToken cancellationToken)
    {
        var ytDlp = ExecutableFinder.Find("yt-dlp");
        var ffmpeg = ExecutableFinder.Find("ffmpeg");
        if (ytDlp is null && ffmpeg is null) throw new YomiException("Neither yt-dlp nor ffmpeg is installed.");

        string? lastError = null;
        void Error(string line)
        {
            onLine(line);
            if (!string.IsNullOrWhiteSpace(line)) lastError = line.Trim();
        }

        async Task<bool> Run(string program, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo(program);
            foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);
            return await ProcessRunner.RunAsync(startInfo, onLine, Error, cancellationToken) == 0;
        }

        if (ytDlp is not null && await Run(ytDlp, "--referer", ProviderOptions.Referer, address,
                "--no-skip-unavailable-fragments", "--fragment-retries", "infinite", "-N", "16", "--newline", "-o", file))
        {
            return;
        }

        if (ffmpeg is not null && await Run(ffmpeg, "-nostdin", "-extension_picky", "0", "-loglevel", "error", "-stats",
                "-headers", $"Referer: {ProviderOptions.Referer}\r\n", "-i", address, "-c", "copy", file))
        {
            return;
        }

        throw new YomiException(lastError is null ? "Download failed." : $"Download failed. {lastError}");
    }
}
