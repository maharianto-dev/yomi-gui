using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using YomiGui.Services;
using YomiGui.Services.SignIn;

namespace YomiGui.Launcher;

/// <summary>The full-screen terminal view shown while the app runs.</summary>
public sealed class TerminalLauncher
{
    private const string EnterScreen = "\u001b[?1049h\u001b[?25l\u001b[2J";
    private const string LeaveScreen = "\u001b[?25h\u001b[?1049l";
    private readonly LaunchOptions _options;
    private readonly LauncherScreen _screen = new(Environment.GetEnvironmentVariable("NO_COLOR") is null);

    private TerminalLauncher(LaunchOptions options) => _options = options;

    public LauncherLog Log { get; } = new();

    /// <summary>Returns null where a full-screen view cannot work: redirected output, services, old consoles.</summary>
    public static TerminalLauncher? TryCreate(LaunchOptions options)
    {
        if (options.Plain || Console.IsInputRedirected || Console.IsOutputRedirected) return null;
        if (Environment.GetEnvironmentVariable("TERM") == "dumb") return null;
        if (OperatingSystem.IsWindows() && !EnableAnsi()) return null;

        Console.OutputEncoding = Encoding.UTF8;
        return new TerminalLauncher(options);
    }

    /// <summary>
    /// When a Yomi already holds the port, asks what to do. Returns false if this copy should not start.
    /// </summary>
    public async Task<bool> ClearTheWayAsync(InstanceControl instance, string? urls)
    {
        var wanted = urls?.Split(';')[0].Replace("://*", "://localhost").Replace("://+", "://localhost") ?? "http://localhost:5230";
        if (!Uri.TryCreate(wanted, UriKind.Absolute, out var address) || instance.Read() is not { } running
            || running.Port != address.Port || await InstanceControl.ProbeAsync(running) is not { } status)
        {
            return true;
        }

        Console.WriteLine();
        Console.WriteLine("  Yomi is already running.");
        Console.WriteLine($"  Address  {TerminalText.Clean(running.Address)}");
        Console.WriteLine($"  Process  {status.ProcessId}");
        if (status.ActiveDownloads > 0)
        {
            Console.WriteLine();
            Console.WriteLine($"  It has {status.ActiveDownloads} download(s) going. Stopping it cancels them.");
        }

        Console.WriteLine();
        Console.WriteLine("  [O] Open it in the browser");
        Console.WriteLine("  [S] Stop it and start here");
        Console.WriteLine("  [Q] Close this window");
        while (true)
        {
            switch (Console.ReadKey(intercept: true).Key)
            {
                case ConsoleKey.O:
                    if (!SystemOpener.Open(running.Address)) Console.WriteLine($"  Open this yourself: {running.Address}");
                    return false;
                case ConsoleKey.S:
                    Console.WriteLine("  Stopping the other copy...");
                    if (await InstanceControl.StopAsync(running)) return true;
                    Console.WriteLine($"  It did not stop. End process {status.ProcessId} yourself. Press any key.");
                    Console.ReadKey(intercept: true);
                    return false;
                case ConsoleKey.Q:
                case ConsoleKey.Escape:
                    return false;
            }
        }
    }

    /// <summary>Runs until the user quits or the host is asked to stop.</summary>
    public async Task RunAsync(WebApplication app)
    {
        var services = app.Services;
        var settings = services.GetRequiredService<SettingsStore>();
        var paths = services.GetRequiredService<AppPaths>();
        var downloads = services.GetRequiredService<DownloadManager>();
        var player = services.GetRequiredService<ExternalPlayerService>();
        var library = services.GetRequiredService<LibraryStore>();
        var signIn = services.GetRequiredService<SignInStore>();
        var stopping = services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        var address = BrowseAddress(services.GetRequiredService<IServer>());

        var clock = Stopwatch.StartNew();
        var noticeUntil = TimeSpan.Zero;
        string? notice = null;
        var confirmQuit = TimeSpan.Zero;
        var confirmReset = TimeSpan.Zero;
        var showLog = false;
        var drawn = "";

        void Say(string message)
        {
            notice = message;
            noticeUntil = clock.Elapsed + TimeSpan.FromSeconds(5);
        }

        void OpenBrowser() => Say(SystemOpener.Open(address) ? "Opening your browser..." : $"Open this address yourself: {address}");

        Console.Write(EnterScreen);
        Console.TreatControlCAsInput = true;
        try
        {
            if (settings.Current.LauncherOpensBrowser && !_options.NoBrowser) OpenBrowser();

            while (!stopping.IsCancellationRequested)
            {
                while (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(intercept: true);
                    if (key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control)) return;
                    switch (key.Key)
                    {
                        case ConsoleKey.Q:
                            if (!downloads.Jobs.Any(job => job.IsActive) || clock.Elapsed < confirmQuit) return;
                            confirmQuit = clock.Elapsed + TimeSpan.FromSeconds(5);
                            Say("Downloads are running. Press Q again to stop them and quit.");
                            break;
                        case ConsoleKey.O:
                            OpenBrowser();
                            break;
                        case ConsoleKey.D:
                            Say(FolderOpener.Open(settings.DownloadFolder) ? "Opening the download folder..." : $"The folder is {settings.DownloadFolder}");
                            break;
                        case ConsoleKey.L:
                            showLog = !showLog;
                            break;
                        case ConsoleKey.A:
                            settings.Update(s => s with { LauncherOpensBrowser = !s.LauncherOpensBrowser });
                            break;
                        case ConsoleKey.S:
                            player.Stop();
                            break;
                        case ConsoleKey.R:
                            if (!signIn.Required)
                            {
                                Say(signIn.ResetPending ? "Already reset. Press O to choose a new password." : "No password is set.");
                            }
                            else if (clock.Elapsed >= confirmReset)
                            {
                                confirmReset = clock.Elapsed + TimeSpan.FromSeconds(5);
                                Say("Press R again to reset the password.");
                            }
                            else
                            {
                                confirmReset = TimeSpan.Zero;
                                Say(ResetPassword(signIn));
                            }

                            break;
                    }
                }

                var history = library.ReadHistory();
                var state = new LauncherState
                {
                    Address = address,
                    DataFolder = paths.DataDirectory,
                    DownloadFolder = settings.DownloadFolder,
                    Uptime = clock.Elapsed,
                    History = history.Count == 0 ? "Nothing watched yet" : $"{history.Count} series · last {history[^1].Title}, ep {history[^1].Episode}",
                    PasswordSet = signIn.Required,
                    PasswordReset = signIn.ResetPending,
                    Playback = player.Current,
                    Downloads = downloads.Jobs,
                    Log = Log.Recent(10),
                    Problems = Log.Count,
                    ShowLog = showLog,
                    OpensBrowser = settings.Current.LauncherOpensBrowser,
                    Notice = clock.Elapsed < noticeUntil ? notice : null,
                    Accent = settings.Current.Theme.Accent,
                };

                var (width, height) = Size();
                var frame = $"{width}x{height}\n" + string.Join("\u001b[K\r\n", _screen.Render(state, width, height));
                if (frame != drawn)
                {
                    var clear = drawn.StartsWith($"{width}x{height}\n", StringComparison.Ordinal) ? "" : "\u001b[2J";
                    Console.Write(Refresh(clear + "\u001b[H" + frame[(frame.IndexOf('\n') + 1)..] + "\u001b[K\u001b[J", height));
                    drawn = frame;
                }

                await Task.Delay(150, CancellationToken.None);
            }
        }
        finally
        {
            Console.TreatControlCAsInput = false;
            Console.Write(LeaveScreen);
        }
    }

    private static string ResetPassword(SignInStore signIn)
    {
        try
        {
            signIn.Reset();
            return "Password reset. Press O to choose a new one.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"Could not reset the password: {TerminalText.Clean(ex.Message)}";
        }
    }

    /// <summary>
    /// Wraps one redraw so the terminal shows it as a single step (synchronised output; terminals without it ignore
    /// the request). The hidden cursor always comes to rest on the empty last row, so effects that follow the
    /// cursor see it stay put. The runtime may show the cursor again after a resize, so it is hidden every time.
    /// </summary>
    public static string Refresh(string content, int height) =>
        $"\u001b[?2026h\u001b[?25l{content}\u001b[{height};1H\u001b[?2026l";

    public static void ReportStartFailure(string reason)
    {
        Console.WriteLine();
        Console.WriteLine("  Yomi could not start.");
        Console.WriteLine($"  {TerminalText.Clean(reason)}");
        Console.WriteLine();
        Console.WriteLine("  Another program, or an older Yomi, may be using the address.");
        Console.WriteLine("  Close it, or start Yomi on another one:");
        Console.WriteLine("      --urls http://localhost:5240");
        Console.WriteLine();
        Console.WriteLine("  Press any key to close.");
        Console.ReadKey(intercept: true);
    }

    public static string BrowseAddress(IServer server)
    {
        var listening = server.Features.Get<IServerAddressesFeature>()?.Addresses.FirstOrDefault() ?? "http://localhost:5230";
        return listening.Replace("://0.0.0.0", "://localhost").Replace("://[::]", "://localhost")
            .Replace("://*", "://localhost").Replace("://+", "://localhost").TrimEnd('/');
    }

    private static (int Width, int Height) Size()
    {
        try
        {
            return (Math.Max(Console.WindowWidth, 20), Math.Max(Console.WindowHeight, 8));
        }
        catch (IOException)
        {
            return (80, 24);
        }
    }

    // Windows consoles only understand escape sequences once virtual terminal processing is switched on.
    private static bool EnableAnsi()
    {
        const int StandardOutput = -11;
        const uint ProcessedOutput = 0x1, VirtualTerminal = 0x4;
        var handle = GetStdHandle(StandardOutput);
        return GetConsoleMode(handle, out var mode) && SetConsoleMode(handle, mode | ProcessedOutput | VirtualTerminal);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr handle, out uint mode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr handle, uint mode);
}
