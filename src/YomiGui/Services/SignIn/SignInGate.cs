using System.Net;
using YomiGui.Services.Torrents;

namespace YomiGui.Services.SignIn;

public enum GateDecision
{
    Allow,
    SignIn,
    NoPassword,
    ChoosePassword,
}

/// <summary>
/// Decides who may talk to Yomi. Without a password only this computer may; with one, everybody signs in,
/// this computer included, because a tunnel or proxy on the same machine looks local too.
/// </summary>
public static class SignInGate
{
    private static readonly string[] LocalNames = ["localhost", "127.0.0.1", "[::1]"];

    private static readonly string[] ProxyHeaders =
        ["CF-Connecting-IP", "CF-Ray", "X-Forwarded-For", "X-Forwarded-Host", "X-Real-IP", "Forwarded"];

    // What the sign-in page itself is made of.
    private static readonly string[] PublicFiles = ["/app.css", "/YomiGui.styles.css", "/favicon.svg", "/images/yomi-wordmark.svg"];

    public static GateDecision Decide(HttpContext context, bool passwordRequired, bool resetPending = false)
    {
        var request = context.Request;
        if (HasOwnSecret(request) || IsPublicFile(request)) return GateDecision.Allow;
        if (!passwordRequired)
        {
            if (!IsThisComputer(context)) return GateDecision.NoPassword;
            return !resetPending || request.Path.Equals("/new-password", StringComparison.OrdinalIgnoreCase)
                ? GateDecision.Allow
                : GateDecision.ChoosePassword;
        }

        if (request.Path.Equals("/login", StringComparison.OrdinalIgnoreCase)) return GateDecision.Allow;
        return context.User.Identity?.IsAuthenticated == true ? GateDecision.Allow : GateDecision.SignIn;
    }

    /// <summary>Asked for by name from this machine, with no sign that a tunnel or proxy passed it on.</summary>
    public static bool IsThisComputer(HttpContext context) =>
        context.Connection.RemoteIpAddress is var address && (address is null || IPAddress.IsLoopback(address))
        && LocalNames.Contains(context.Request.Host.Host, StringComparer.OrdinalIgnoreCase)
        && !ProxyHeaders.Any(context.Request.Headers.ContainsKey);

    /// <summary>Who is guessing. A proxy on this machine is trusted to name the visitor behind it.</summary>
    public static string ClientKey(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if ((address is null || IPAddress.IsLoopback(address))
            && IPAddress.TryParse(context.Request.Headers["CF-Connecting-IP"].ToString(), out var visitor))
        {
            return visitor.ToString();
        }

        return address?.ToString() ?? "unknown";
    }

    // The relay and the torrent stream are reached by players that hold no cookie, through an unguessable
    // address; the instance requests carry a secret only this user can read. All three check that themselves.
    private static bool HasOwnSecret(HttpRequest request)
    {
        if (request.Path.StartsWithSegments("/stream", out var rest))
        {
            return (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
                && rest.Value is { Length: > 1 } token && token.IndexOf('/', 1) < 0;
        }

        if (request.Path.StartsWithSegments(TorrentStreamEndpoint.Prefix))
        {
            // Checked against the per-run key by the endpoint itself.
            return HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);
        }

        return request.Path.Equals("/instance", StringComparison.OrdinalIgnoreCase)
            || request.Path.Equals("/instance/stop", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPublicFile(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        && (PublicFiles.Contains(request.Path.Value, StringComparer.Ordinal) || request.Path.StartsWithSegments("/fonts"));
}
