using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using YomiGui.Services.Provider;

namespace YomiGui.Services.Streaming;

public sealed record RelayedContent(ReadOnlyMemory<byte> Body, string ContentType);

/// <summary>
/// One playback or download. Its random token is the only thing that grants access to the relay.
/// Local players need segment timestamps rebased; the browser and the downloaders align them themselves.
/// </summary>
public sealed class RelaySession(string token, bool rebaseTimestamps)
{
    private long _offset = -1;

    public string Token { get; } = token;
    public bool RebaseTimestamps { get; } = rebaseTimestamps;
    internal DateTimeOffset LastUsed { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Path on this app that serves the upstream address through the relay.</summary>
    public string LocalPath(string upstreamUrl) => $"/stream/{Token}?u={Base64Url.EncodeToString(Encoding.UTF8.GetBytes(upstreamUrl))}";

    // The first segment seen fixes the offset for the whole session.
    internal long Offset(long? firstPts)
    {
        if (firstPts is { } pts) Interlocked.CompareExchange(ref _offset, pts, -1);
        return Math.Max(0, Interlocked.Read(ref _offset));
    }
}

/// <summary>Fetches the provider's playlists, segments and subtitles with the headers it expects.</summary>
public sealed class StreamRelay(IHttpClientFactory clients, IServer server)
{
    private static readonly TimeSpan IdleLimit = TimeSpan.FromHours(6);
    private readonly ConcurrentDictionary<string, RelaySession> _sessions = new(StringComparer.Ordinal);

    public RelaySession Open(bool rebaseTimestamps)
    {
        foreach (var stale in _sessions.Values.Where(s => DateTimeOffset.UtcNow - s.LastUsed > IdleLimit))
        {
            Close(stale.Token);
        }

        var session = new RelaySession(Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(18)), rebaseTimestamps);
        _sessions[session.Token] = session;
        return session;
    }

    public RelaySession? Find(string token) => _sessions.GetValueOrDefault(token);

    public void Close(string token) => _sessions.TryRemove(token, out _);

    /// <summary>Full loopback address, for players and downloaders running outside the browser.</summary>
    public string Address(RelaySession session, string upstreamUrl)
    {
        return LoopbackAddress() + session.LocalPath(upstreamUrl);
    }

    /// <summary>Loopback base address of this app, e.g. http://127.0.0.1:5000, for local players.</summary>
    public string LoopbackAddress()
    {
        var listening = server.Features.Get<IServerAddressesFeature>()?.Addresses.FirstOrDefault(a => a.StartsWith("http:", StringComparison.Ordinal))
            ?? throw new YomiException("The app is not listening on an http address, so a local player cannot reach it.");
        return LoopbackBase(listening);
    }

    public static string LoopbackBase(string listening)
    {
        var address = new Uri(listening.Replace("://*", "://127.0.0.1").Replace("://+", "://127.0.0.1"));
        var host = address.Host is "localhost" or "0.0.0.0" or "[::]" ? "127.0.0.1" : address.Host;
        return $"http://{host}:{address.Port}";
    }

    public static string? Decode(string? encoded)
    {
        try
        {
            if (string.IsNullOrEmpty(encoded)) return null;
            var url = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(encoded.TrimEnd('=')));
            return Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Scheme == Uri.UriSchemeHttps ? url : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    public async Task<RelayedContent> FetchAsync(RelaySession session, string url, CancellationToken cancellationToken)
    {
        session.LastUsed = DateTimeOffset.UtcNow;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Referrer = new Uri(ProviderOptions.Referer);
        using var response = await clients.CreateClient(ProviderOptions.HttpClientName).SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return Transform(session, url, body);
    }

    public static RelayedContent Transform(RelaySession session, string url, byte[] body)
    {
        if (url.Contains(".m3u8", StringComparison.OrdinalIgnoreCase) || body.AsSpan().StartsWith("#EXTM3U"u8))
        {
            var playlist = Playlists.Rewrite(Encoding.UTF8.GetString(body), new Uri(url), session.LocalPath);
            return Text(playlist, "application/vnd.apple.mpegurl");
        }

        if (url.Contains(".vtt", StringComparison.OrdinalIgnoreCase) || body.AsSpan().StartsWith("WEBVTT"u8))
        {
            return Text(Playlists.SanitizeWebVtt(Encoding.UTF8.GetString(body)), "text/vtt; charset=utf-8");
        }

        var segment = TransportStream.StripWrapper(body);
        if (session.RebaseTimestamps && segment.Length >= 188 && segment.Span[0] == 0x47)
        {
            segment = TransportStream.Rebase(segment.Span, session.Offset(TransportStream.FirstPts(segment.Span)));
        }

        return new RelayedContent(segment, "video/mp2t");

        static RelayedContent Text(string text, string type) => new(Encoding.UTF8.GetBytes(text), type);
    }
}
