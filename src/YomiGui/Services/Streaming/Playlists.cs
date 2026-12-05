using System.Text;

namespace YomiGui.Services.Streaming;

public static class Playlists
{
    /// <summary>Points every address line of an HLS playlist at the relay.</summary>
    public static string Rewrite(string playlist, Uri source, Func<string, string> localAddress)
    {
        var output = new StringBuilder(playlist.Length * 2);
        foreach (var line in playlist.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n'))
        {
            var address = line.Trim();
            output.Append(address.Length == 0 || address.StartsWith('#') ? line : localAddress(new Uri(source, address).AbsoluteUri));
            output.Append('\n');
        }

        return output.ToString();
    }

    /// <summary>
    /// Some releases put a blank line inside a cue. WebVTT ends a cue there and parsers stop reading,
    /// so such orphan blocks are folded back into the preceding cue.
    /// </summary>
    public static string SanitizeWebVtt(string text)
    {
        var blocks = text.TrimStart('﻿').ReplaceLineEndings("\n").Trim('\n').Split("\n\n");
        var output = new List<List<string>>();
        var inCue = false;
        foreach (var block in blocks)
        {
            if (string.IsNullOrWhiteSpace(block)) continue;
            var lines = block.Trim('\n').Split('\n').ToList();
            var isCue = lines[0].Contains("-->") || (lines.Count > 1 && lines[1].Contains("-->"));
            var first = lines[0].Trim();
            var isMeta = first.StartsWith("WEBVTT", StringComparison.Ordinal) || first.StartsWith("NOTE", StringComparison.Ordinal)
                || first.StartsWith("STYLE", StringComparison.Ordinal) || first.StartsWith("REGION", StringComparison.Ordinal);

            if (isCue || isMeta || !inCue)
            {
                output.Add(lines);
                inCue = isCue;
            }
            else
            {
                output[^1].AddRange(lines);
            }
        }

        return string.Join("\n\n", output.Select(lines => string.Join('\n', lines))) + "\n\n";
    }
}
