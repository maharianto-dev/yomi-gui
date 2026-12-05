namespace YomiGui.Launcher;

/// <summary>Keeps recent warnings and errors for the launcher, which has no room for a scrolling log.</summary>
public sealed class LauncherLog : ILoggerProvider
{
    private const int Capacity = 100;
    private readonly Queue<string> _lines = new();
    private readonly Lock _gate = new();

    public int Count
    {
        get { lock (_gate) { return _lines.Count; } }
    }

    public IReadOnlyList<string> Recent(int count)
    {
        lock (_gate) { return _lines.TakeLast(count).ToList(); }
    }

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName[(categoryName.LastIndexOf('.') + 1)..]);

    public void Dispose()
    {
    }

    private void Add(string line)
    {
        lock (_gate)
        {
            _lines.Enqueue(line.ReplaceLineEndings(" "));
            if (_lines.Count > Capacity) _lines.Dequeue();
        }
    }

    private sealed class Logger(LauncherLog owner, string source) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel is >= LogLevel.Warning and not LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            var level = logLevel == LogLevel.Warning ? "warn" : "fail";
            var detail = exception is null ? "" : $" ({exception.Message})";
            owner.Add($"{DateTime.Now:HH:mm:ss} {level} {source}: {formatter(state, exception)}{detail}");
        }
    }
}
