using System.Diagnostics;
using YomiGui.Services;

namespace YomiGui.Launcher;

/// <summary>
/// A double-click in a Linux file manager starts the program without a terminal, where it would run unseen and
/// hold the port. In that case it is started again inside a terminal.
/// </summary>
public static class DesktopLaunch
{
    private const string Marker = "YOMI_IN_TERMINAL";

    // Each terminal with the arguments that come before the program to run.
    private static readonly (string Name, string[] Prefix)[] Terminals =
    [
        ("xdg-terminal-exec", []),
        ("ghostty", ["-e"]),
        ("ptyxis", ["--"]),
        ("kgx", ["--"]),
        ("gnome-terminal", ["--"]),
        ("konsole", ["-e"]),
        ("kitty", []),
        ("alacritty", ["-e"]),
        ("foot", []),
        ("xterm", ["-e"]),
    ];

    /// <param name="env">Reads an environment variable.</param>
    /// <param name="input">What standard input is connected to, such as "/dev/null" or "pipe:[1]".</param>
    /// <param name="output">The same for standard output.</param>
    /// <param name="processId">This process's id.</param>
    public static bool Detected(Func<string, string?> env, string? input, string? output, int processId)
    {
        var graphical = !string.IsNullOrEmpty(env("WAYLAND_DISPLAY")) || !string.IsNullOrEmpty(env("DISPLAY"));
        // A systemd service names its own process here; programs started from the desktop only inherit another's.
        var service = env("SYSTEMD_EXEC_PID") == processId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        // Pipes and files mean a script is collecting the output, so it is left alone.
        var unseen = input == "/dev/null" && (output == "/dev/null" || output?.StartsWith("socket:", StringComparison.Ordinal) == true);
        return graphical && unseen && !service && string.IsNullOrEmpty(env(Marker));
    }

    /// <summary>True when this process should exit: either a terminal took over, or there was nowhere to show Yomi.</summary>
    public static bool HandOver(LaunchOptions options, string[] arguments)
    {
        if (options.Plain || !OperatingSystem.IsLinux()) return false;
        if (!Detected(Environment.GetEnvironmentVariable, Target(0), Target(1), Environment.ProcessId)) return false;

        var program = Environment.ProcessPath;
        if (program is null || Path.GetFileNameWithoutExtension(program) == "dotnet") return false;

        foreach (var (name, prefix) in Terminals)
        {
            if (ExecutableFinder.Find(name) is not { } terminal) continue;
            var startInfo = new ProcessStartInfo(terminal);
            foreach (var argument in prefix.Append(program).Concat(arguments)) startInfo.ArgumentList.Add(argument);
            startInfo.Environment[Marker] = "1";
            try
            {
                using var process = Process.Start(startInfo);
                if (process is not null) return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Try the next terminal.
            }
        }

        Notify("No terminal program was found. Start Yomi from a terminal, or with --plain.");
        return true;
    }

    private static string? Target(int descriptor)
    {
        try
        {
            return new FileInfo($"/proc/self/fd/{descriptor}").LinkTarget;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static void Notify(string message)
    {
        Console.Error.WriteLine(message);
        if (ExecutableFinder.Find("notify-send") is not { } notify) return;
        var startInfo = new ProcessStartInfo(notify);
        startInfo.ArgumentList.Add("Yomi");
        startInfo.ArgumentList.Add(message);
        using var process = Process.Start(startInfo);
    }
}
