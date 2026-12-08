using System.Globalization;
using System.Xml.Linq;
using YomiGui.Models;

namespace YomiGui.Services.Feeds;

/// <summary>Reads nyaa.si RSS documents into <see cref="Release"/> records.</summary>
public static class NyaaRssParser
{
    private static readonly XNamespace Nyaa = "https://nyaa.si/xmlns/nyaa";

    /// <summary>Parses every item of the feed into a release.</summary>
    /// <param name="document">The parsed RSS document.</param>
    /// <returns>One release per <c>channel/item</c>, in document order.</returns>
    /// <exception cref="FormatException">A required element or size unit is missing or unknown.</exception>
    public static IReadOnlyList<Release> Parse(XDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var releases = new List<Release>();
        foreach (var item in document.Descendants("item"))
        {
            releases.Add(ParseItem(item));
        }

        return releases;
    }

    private static Release ParseItem(XElement item)
    {
        var title = RequiredText(item, "title");
        var guid = RequiredText(item, "guid");
        var publishedAt = RequiredText(item, "pubDate");
        var torrentUrl = (string?)item.Element("link");

        var infoHash = (string?)item.Element(Nyaa + "infoHash");
        var magnet = infoHash is null
            ? null
            : $"magnet:?xt=urn:btih:{infoHash}&dn={Uri.EscapeDataString(title)}";

        return new Release
        {
            Guid = guid,
            Title = title,
            TorrentUrl = torrentUrl,
            InfoHash = infoHash,
            Magnet = magnet,
            Seeders = int.Parse(RequiredText(item, "seeders", Nyaa), CultureInfo.InvariantCulture),
            Size = ParseSize(RequiredText(item, "size", Nyaa)),
            PublishedAt = DateTimeOffset.Parse(publishedAt.Replace("-0000", "+0000"), CultureInfo.InvariantCulture),
            Episode = EpisodeParser.Parse(title),
        };
    }

    private static string RequiredText(XElement item, string name, XNamespace? ns = null)
    {
        var element = ns is null ? item.Element(name) : item.Element(ns + name);
        if (element is null)
        {
            throw new FormatException($"Feed item is missing the required element '{name}'.");
        }

        var text = element.Value.Trim();
        if (text.Length == 0)
        {
            throw new FormatException($"Feed element '{name}' is empty.");
        }

        return text;
    }

    private static long ParseSize(string text)
    {
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            throw new FormatException($"Unrecognised nyaa size '{text}'.");
        }

        var value = double.Parse(parts[0], CultureInfo.InvariantCulture);
        var unit = parts[1] switch
        {
            "B" => 1d,
            "KiB" => 1024d,
            "MiB" => 1024d * 1024d,
            "GiB" => 1024d * 1024d * 1024d,
            "TiB" => 1024d * 1024d * 1024d * 1024d,
            _ => throw new FormatException($"Unknown nyaa size unit '{parts[1]}'."),
        };

        return (long)Math.Round(value * unit);
    }
}
