using System.Security.Cryptography;
using System.Text;

namespace YomiGui.Services.Torrents;

/// <summary>
/// An unguessable address handed to players that hold no cookie, so a torrent stream can be reached
/// from outside the browser without going through sign-in. Made fresh for every run.
/// </summary>
public sealed class TorrentStreamKey
{
    /// <summary>The key itself, to be pasted into a player's link.</summary>
    public string Value { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    /// <summary>Whether the given query value is this run's key. Compares in constant time.</summary>
    public bool Matches(string? key) =>
        key is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(Value));
}
