using System.Security.Cryptography;
using System.Text.Json;

namespace YomiGui.Services.SignIn;

/// <summary>
/// The optional password, kept as a salted hash in the data folder. Deleting the file there turns sign-in off.
/// A file that exists but cannot be read keeps Yomi locked rather than opening it.
/// </summary>
public sealed class SignInStore(AppPaths paths)
{
    public const int MinimumLength = 10;
    public const int MaximumLength = 200;

    private const int Iterations = 600_000;
    private const int HashBytes = 32;
    private readonly Lock _gate = new();

    public bool Required => Read().Required;

    /// <summary>The password was reset: the next visit from this computer is asked to choose a new one.</summary>
    public bool ResetPending => !Required && File.Exists(paths.SignInResetFile);

    /// <summary>Changes with every new password, which ends sign-ins made with the old one.</summary>
    public string? Stamp => Read().Entry?.Stamp;

    public bool Verify(string password)
    {
        if (password.Length > MaximumLength || Read().Entry is not { } entry) return false;
        var actual = Derive(password, Convert.FromBase64String(entry.Salt), entry.Iterations);
        return CryptographicOperations.FixedTimeEquals(actual, Convert.FromBase64String(entry.Hash));
    }

    public void Set(string password)
    {
        if (password.Length < MinimumLength) throw new YomiException($"Use at least {MinimumLength} characters.");
        if (password.Length > MaximumLength) throw new YomiException($"Use at most {MaximumLength} characters.");

        var salt = RandomNumberGenerator.GetBytes(16);
        var entry = new Entry(
            Convert.ToBase64String(salt),
            Convert.ToBase64String(Derive(password, salt, Iterations)),
            Iterations,
            Convert.ToHexString(RandomNumberGenerator.GetBytes(16)));

        lock (_gate)
        {
            Directory.CreateDirectory(paths.DataDirectory);
            var temporary = $"{paths.SignInFile}.{Environment.ProcessId}.tmp";
            File.Delete(temporary);
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var writer = new StreamWriter(temporary, System.Text.Encoding.UTF8, options))
            {
                writer.Write(JsonSerializer.Serialize(entry));
            }

            File.Move(temporary, paths.SignInFile, overwrite: true);
            File.Delete(paths.SignInResetFile);
        }
    }

    public void Remove()
    {
        lock (_gate)
        {
            if (!Directory.Exists(paths.DataDirectory)) return;
            File.Delete(paths.SignInFile);
            File.Delete(paths.SignInResetFile);
        }
    }

    /// <summary>Forgets the password and asks for a new one. Offered only to whoever runs Yomi.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            Directory.CreateDirectory(paths.DataDirectory);
            File.WriteAllText(paths.SignInResetFile, "");
            File.Delete(paths.SignInFile);
        }
    }

    private (bool Required, Entry? Entry) Read()
    {
        try
        {
            string text;
            lock (_gate) { text = File.ReadAllText(paths.SignInFile); }
            var entry = JsonSerializer.Deserialize<Entry>(text);
            return (true, IsUsable(entry) ? entry : null);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return (false, null);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return (true, null);
        }
    }

    private static bool IsUsable(Entry? entry)
    {
        if (entry is not { Iterations: > 0 and <= 5_000_000, Salt: not null, Hash: not null, Stamp.Length: > 0 }) return false;
        Span<byte> buffer = stackalloc byte[128];
        return Convert.TryFromBase64String(entry.Salt, buffer, out var salt) && salt >= 8
            && Convert.TryFromBase64String(entry.Hash, buffer, out var hash) && hash == HashBytes;
    }

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashBytes);

    private sealed record Entry(string Salt, string Hash, int Iterations, string Stamp);
}
