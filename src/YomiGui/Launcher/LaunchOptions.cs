namespace YomiGui.Launcher;

/// <summary>Switches of the launcher; everything else is passed on to the web host.</summary>
public sealed record LaunchOptions(bool Plain, bool NoBrowser, bool Help, string[] HostArguments)
{
    public const string HelpText = """
        Usage: YomiGui [options]

          --plain          plain log output instead of the terminal launcher
          --no-browser     do not open the browser at start
          --urls <address> listen somewhere else (default http://localhost:5230)
          --help           show this text
        """;

    public static LaunchOptions Parse(string[] arguments)
    {
        bool Has(params string[] names) => arguments.Any(a => names.Contains(a, StringComparer.OrdinalIgnoreCase));
        string[] own = ["--plain", "--no-browser", "--help", "-h"];
        return new LaunchOptions(
            Has("--plain"),
            Has("--no-browser"),
            Has("--help", "-h"),
            arguments.Where(a => !own.Contains(a, StringComparer.OrdinalIgnoreCase)).ToArray());
    }
}
