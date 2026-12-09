using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.StaticWebAssets;
using YomiGui.Components;
using YomiGui.Launcher;
using YomiGui.Services;
using YomiGui.Services.Feeds;
using YomiGui.Services.Notifications;
using YomiGui.Services.Provider;
using YomiGui.Services.SignIn;
using YomiGui.Services.Streaming;
using YomiGui.Services.Torrents;
using YomiGui.Services.Watchlist;

var options = LaunchOptions.Parse(args);
if (options.Help)
{
    Console.WriteLine(LaunchOptions.HelpText);
    return 0;
}

if (DesktopLaunch.HandOver(options, args)) return 0;

// In a real terminal the app shows its launcher instead of a scrolling log.
var launcher = TerminalLauncher.TryCreate(options);

// A published app carries wwwroot beside the binary, so it can be started from any directory.
var published = Directory.Exists(Path.Combine(AppContext.BaseDirectory, "wwwroot"));
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = options.HostArguments,
    ContentRootPath = published ? AppContext.BaseDirectory : null,
});

// Static assets also resolve when the build output is run directly outside Development.
StaticWebAssetsLoader.UseStaticWebAssets(builder.Environment, builder.Configuration);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

if (launcher is not null)
{
    builder.Logging.ClearProviders();
    builder.Logging.AddProvider(launcher.Log);
}

var paths = new AppPaths();
// Cookie keys live with the app's own data, so they survive moving or rebuilding the app. The cookie has its
// own name because every app on localhost shares one cookie jar.
var keys = Directory.CreateDirectory(Path.Combine(paths.DataDirectory, "keys"));
if (!OperatingSystem.IsWindows()) keys.UnixFileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
builder.Services.AddDataProtection().SetApplicationName("yomi-gui").PersistKeysToFileSystem(keys);
builder.Services.AddAntiforgery(options => options.Cookie.Name = "yomi-gui.antiforgery");
// The keys are protected by the folder's permissions; the notice about that is not actionable.
builder.Logging.AddFilter("Microsoft.AspNetCore.DataProtection.KeyManagement.XmlKeyManager", LogLevel.Error);

builder.Services.AddYomiSignIn();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(paths);
builder.Services.AddSingleton<InstanceControl>();
builder.Services.AddSingleton<SettingsStore>();
builder.Services.AddSingleton<LibraryStore>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<WatchlistStore>();
builder.Services.AddSingleton<NotificationCenter>();
builder.Services.AddSingleton<FeedStore>();
builder.Services.AddSingleton<FeedChecker>();
builder.Services.AddHostedService<FeedPollingService>();
builder.Services.AddSingleton<TorrentStore>();
builder.Services.AddSingleton<TorrentManager>();
builder.Services.AddHostedService(services => services.GetRequiredService<TorrentManager>());
builder.Services.AddSingleton<ITorrentQueue>(services => services.GetRequiredService<TorrentManager>());
builder.Services.AddSingleton<TorrentStreamKey>();
builder.Services.AddSingleton<ProviderClient>();
builder.Services.AddSingleton<StreamResolver>();
builder.Services.AddSingleton<StreamRelay>();
builder.Services.AddSingleton<WallpaperStore>();
builder.Services.AddSingleton<ExternalPlayerService>();
builder.Services.AddSingleton<DownloadManager>();
builder.Services.AddHostedService(services => services.GetRequiredService<DownloadManager>());
builder.Services.AddScoped<PlayCoordinator>();
builder.Services.AddScoped<ToastService>();

builder.Services.AddHttpClient<IAniListClient, AniListClient>(client =>
{
    client.BaseAddress = new Uri("https://graphql.anilist.co");
    client.Timeout = TimeSpan.FromSeconds(20);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("yomi-gui/1.0");
    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
});

builder.Services.AddHttpClient<IFeedSource, NyaaFeedSource>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("yomi-gui/1.0");
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
});

builder.Services.AddHttpClient(nameof(MonoTorrentEngine), client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("yomi-gui/1.0");
});

builder.Services.AddSingleton<ITorrentEngine>(services => new MonoTorrentEngine(
    services.GetRequiredService<SettingsStore>(),
    services.GetRequiredService<AppPaths>(),
    services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(MonoTorrentEngine)),
    services.GetRequiredService<ILogger<MonoTorrentEngine>>()));

builder.Services.AddHttpClient(ProviderOptions.HttpClientName, client =>
    {
        client.Timeout = TimeSpan.FromSeconds(60);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(ProviderOptions.UserAgent);
        client.DefaultRequestHeaders.Accept.ParseAdd("*/*");
    })
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    });
// Segment requests would otherwise fill the console.
builder.Logging.AddFilter($"System.Net.Http.HttpClient.{ProviderOptions.HttpClientName}", LogLevel.Warning);

if (launcher is not null && !await launcher.ClearTheWayAsync(new InstanceControl(paths), builder.Configuration["urls"]))
{
    return 0;
}

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseYomiSignIn();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapYomiEndpoints();
app.MapTorrentStream();
app.MapYomiSignIn();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

var instance = app.Services.GetRequiredService<InstanceControl>();
app.Lifetime.ApplicationStarted.Register(() => instance.Announce(TerminalLauncher.BrowseAddress(app.Services.GetRequiredService<IServer>())));
app.Lifetime.ApplicationStopping.Register(instance.Withdraw);

await using (app)
{
    if (launcher is null)
    {
        await app.RunAsync();
        return 0;
    }

    try
    {
        await app.StartAsync();
    }
    catch (IOException ex)
    {
        TerminalLauncher.ReportStartFailure(ex.Message);
        return 1;
    }

    await launcher.RunAsync(app);
    Console.WriteLine("Closing Yomi...");
    await app.StopAsync();
}

Console.WriteLine("Yomi closed. See you next episode.");
return 0;
