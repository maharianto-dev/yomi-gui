using YomiGui.Services.Streaming;

namespace YomiGui.Services;

public static class Endpoints
{
    public static void MapYomiEndpoints(this IEndpointRouteBuilder routes)
    {
        // The browser and local players only talk to this app, which fetches from the provider for them.
        routes.MapGet("/stream/{token}", RelayAsync);

        // For a second start of Yomi; see InstanceControl.
        routes.MapGet("/instance", (HttpContext context, InstanceControl instance, DownloadManager downloads) =>
            instance.Accepts(context.Request.Headers[InstanceControl.Header])
                ? Results.Json(new InstanceStatus(Environment.ProcessId, downloads.Jobs.Count(job => job.IsActive)))
                : Results.NotFound());

        routes.MapPost("/instance/stop", (HttpContext context, InstanceControl instance, IHostApplicationLifetime lifetime) =>
        {
            if (!instance.Accepts(context.Request.Headers[InstanceControl.Header])) return Results.NotFound();
            // Stop only after the answer is on its way.
            context.Response.OnCompleted(() =>
            {
                lifetime.StopApplication();
                return Task.CompletedTask;
            });
            return Results.Ok();
        });

        routes.MapGet("/wallpaper/{section}", (string section, WallpaperStore wallpapers) =>
            wallpapers.Find(section) is { } file ? Results.File(file.Path, file.ContentType) : Results.NotFound());
    }

    private static async Task RelayAsync(string token, string? u, HttpContext context, StreamRelay relay, ILogger<StreamRelay> logger)
    {
        if (relay.Find(token) is not { } session || StreamRelay.Decode(u) is not { } url)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var content = await relay.FetchAsync(session, url, timeout.Token);
            context.Response.ContentType = content.ContentType;
            context.Response.ContentLength = content.Body.Length;
            await context.Response.Body.WriteAsync(content.Body, context.RequestAborted);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The player moved on, for example after a seek.
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !context.Response.HasStarted)
        {
            logger.LogWarning("Upstream unavailable: {Message}", ex.Message);
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
        }
    }
}
