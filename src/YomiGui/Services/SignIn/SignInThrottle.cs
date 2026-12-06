namespace YomiGui.Services.SignIn;

public enum AttemptResult
{
    Accepted,
    Wrong,
    Locked,
    Busy,
}

/// <summary>
/// Slows password guessing. Passwords are checked one at a time, and an address that keeps failing has to wait,
/// from one minute doubling up to fifteen.
/// </summary>
public sealed class SignInThrottle(TimeProvider clock)
{
    public const int FreeAttempts = 5;

    private const int QueueLimit = 8;
    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Memory = TimeSpan.FromHours(1);

    private readonly SemaphoreSlim _one = new(1, 1);
    private readonly Dictionary<string, Record> _records = new(StringComparer.Ordinal);
    private int _waiting;

    public async Task<(AttemptResult Result, TimeSpan Wait)> TryAsync(string client, Func<bool> verify, CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref _waiting) > QueueLimit)
        {
            Interlocked.Decrement(ref _waiting);
            return (AttemptResult.Busy, TimeSpan.FromSeconds(5));
        }

        try
        {
            await _one.WaitAsync(cancellationToken);
            try
            {
                return Attempt(client, verify);
            }
            finally
            {
                _one.Release();
            }
        }
        finally
        {
            Interlocked.Decrement(ref _waiting);
        }
    }

    private (AttemptResult, TimeSpan) Attempt(string client, Func<bool> verify)
    {
        var now = clock.GetUtcNow();
        foreach (var stale in _records.Where(pair => now - pair.Value.Last > Memory).Select(pair => pair.Key).ToList())
        {
            _records.Remove(stale);
        }

        var record = _records.GetValueOrDefault(client);
        if (record is not null && record.Until > now) return (AttemptResult.Locked, record.Until - now);

        if (verify())
        {
            _records.Remove(client);
            return (AttemptResult.Accepted, TimeSpan.Zero);
        }

        var failures = (record?.Failures ?? 0) + 1;
        var wait = failures < FreeAttempts
            ? TimeSpan.Zero
            : TimeSpan.FromMinutes(Math.Min(LongestWait.TotalMinutes, Math.Pow(2, failures - FreeAttempts)));
        _records[client] = new Record(failures, now + wait, now);
        return (AttemptResult.Wrong, wait);
    }

    private sealed record Record(int Failures, DateTimeOffset Until, DateTimeOffset Last);
}
