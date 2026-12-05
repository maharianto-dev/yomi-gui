using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace YomiGui.Services;

public sealed record InstanceRecord(int Port, string Address, string Secret);

public sealed record InstanceStatus(int ProcessId, int ActiveDownloads);

/// <summary>
/// Lets a second start recognise and stop a running Yomi. The running copy writes a secret into its data folder,
/// readable only by the user, and both requests require it in a header that web pages cannot send here.
/// </summary>
public sealed class InstanceControl(AppPaths paths)
{
    public const string Header = "X-Yomi-Control";
    private readonly string _secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    private string File => Path.Combine(paths.DataDirectory, "instance.json");

    public bool Accepts(string? secret) =>
        secret is not null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(_secret));

    public void Announce(string address)
    {
        var record = new InstanceRecord(new Uri(address).Port, address, _secret);
        var options = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        System.IO.File.Delete(File);
        using var writer = new StreamWriter(File, Encoding.UTF8, options);
        writer.Write(JsonSerializer.Serialize(record));
    }

    public void Withdraw()
    {
        // A copy started later on another port may own the file by now.
        if (Read()?.Secret == _secret) System.IO.File.Delete(File);
    }

    public InstanceRecord? Read()
    {
        try
        {
            return System.IO.File.Exists(File) ? JsonSerializer.Deserialize<InstanceRecord>(System.IO.File.ReadAllText(File)) : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The running copy's status, or null when it does not answer.</summary>
    public static async Task<InstanceStatus?> ProbeAsync(InstanceRecord record)
    {
        try
        {
            using var client = Client(record);
            return await client.GetFromJsonAsync<InstanceStatus>("instance");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Asks the running copy to quit and waits until it stops answering.</summary>
    public static async Task<bool> StopAsync(InstanceRecord record)
    {
        try
        {
            using var client = Client(record);
            using var response = await client.PostAsync("instance/stop", null);
            if (!response.IsSuccessStatusCode) return false;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            return false;
        }

        for (var attempt = 0; attempt < 80; attempt++)
        {
            await Task.Delay(250);
            if (await ProbeAsync(record) is null && PortIsFree(record.Port)) return true;
        }

        return false;
    }

    private static bool PortIsFree(int port)
    {
        try
        {
            using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, port);
            listener.Start();
            return true;
        }
        catch (System.Net.Sockets.SocketException)
        {
            return false;
        }
    }

    private static HttpClient Client(InstanceRecord record)
    {
        var client = new HttpClient(new SocketsHttpHandler { UseProxy = false })
        {
            BaseAddress = new Uri(record.Address.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(3),
        };
        client.DefaultRequestHeaders.Add(Header, record.Secret);
        return client;
    }
}
