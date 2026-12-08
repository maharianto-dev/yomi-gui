using System.Text.Json;

namespace YomiGui.Services.Storage;

/// <summary>One JSON document on disk, cached in memory, written atomically under a lock.</summary>
public sealed class JsonFileStore<T> where T : class
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _path;
    private readonly Lock _gate = new();
    private T _current;

    // empty: value used when the file does not exist yet.
    public JsonFileStore(string path, Func<T> empty)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(empty);
        _path = path;
        _current = Load(empty);
    }

    public event Action? Changed;

    public T Current
    {
        get { lock (_gate) { return _current; } }
    }

    public void Update(Func<T, T> change)
    {
        lock (_gate)
        {
            var next = change(_current);
            var directory = Path.GetDirectoryName(_path);
            if (string.IsNullOrEmpty(directory))
            {
                throw new InvalidOperationException($"Could not determine directory for {_path}.");
            }

            Directory.CreateDirectory(directory);
            AtomicFile.Write(_path, JsonSerializer.Serialize(next, JsonOptions));
            _current = next;
        }

        Changed?.Invoke();
    }

    private T Load(Func<T> empty)
    {
        if (!File.Exists(_path))
        {
            return empty();
        }

        var loaded = JsonSerializer.Deserialize<T>(File.ReadAllText(_path));
        if (loaded is null)
        {
            throw new InvalidDataException($"{_path} contains null.");
        }

        return loaded;
    }
}
