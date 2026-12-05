using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace YomiGui.Services.Provider;

public static partial class SourceCrypto
{
    /// <summary>Decrypts the provider's "enc" source field (AES-256-CBC, URL-safe base64) to its JSON text.</summary>
    public static string Decrypt(string encoded)
    {
        try
        {
            using var aes = Aes.Create();
            aes.Key = ProviderOptions.SourceKey.ToArray();
            var plain = aes.DecryptCbc(Base64Url.DecodeFromChars(encoded.TrimEnd('=')), ProviderOptions.SourceIv);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            throw new YomiException("The provider's encrypted source could not be opened. Its key may have changed.");
        }
    }

    /// <summary>Appends the short-lived CDN token to playlist addresses that carry a source key.</summary>
    public static string Sign(string playlistUrl, DateTimeOffset now)
    {
        var match = SourceKeyPath().Match(playlistUrl);
        if (!match.Success) return playlistUrl;

        var key = $"{match.Groups[1].Value}/{match.Groups[2].Value}".ToLowerInvariant();
        var message = Encoding.UTF8.GetBytes(
            string.Create(CultureInfo.InvariantCulture, $"{now.ToUnixTimeSeconds() + 90}|{key}"));
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(ProviderOptions.CdnTokenSecret), message);
        var token = $"{Base64Url.EncodeToString(message)}.{Base64Url.EncodeToString(signature)}";
        return $"{playlistUrl}{(playlistUrl.Contains('?') ? '&' : '?')}token={token}";
    }

    [GeneratedRegex(".*/([a-fA-F0-9]{32})/([a-fA-F0-9]{32})/")]
    private static partial Regex SourceKeyPath();
}
