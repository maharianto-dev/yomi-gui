using System.Xml;
using System.Xml.Linq;
using YomiGui.Models;

namespace YomiGui.Services.Feeds;

/// <summary>Fetches and parses a nyaa.si RSS feed over HTTP.</summary>
public sealed class NyaaFeedSource(HttpClient http) : IFeedSource
{
    /// <inheritdoc/>
    /// <exception cref="HttpRequestException">The feed could not be downloaded.</exception>
    /// <exception cref="FormatException">The response is not a valid nyaa RSS document.</exception>
    public async Task<IReadOnlyList<Release>> FetchAsync(Uri url, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(url);

        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        try
        {
            var document = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken);
            return NyaaRssParser.Parse(document);
        }
        catch (XmlException ex)
        {
            throw new FormatException("The feed is not valid RSS: " + ex.Message, ex);
        }
    }
}
