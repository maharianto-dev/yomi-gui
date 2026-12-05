namespace YomiGui.Services.Streaming;

/// <summary>Repairs applied to what the video host serves.</summary>
public static class TransportStream
{
    private const int PacketSize = 188;

    /// <summary>The host puts image bytes in front of each segment; returns the part from the first MPEG-TS packet.</summary>
    public static ReadOnlyMemory<byte> StripWrapper(ReadOnlyMemory<byte> body)
    {
        var data = body.Span;
        for (var offset = 0; offset < Math.Min(512, data.Length - 3 * PacketSize); offset++)
        {
            if (data[offset] == 0x47 && data[offset + PacketSize] == 0x47 && data[offset + 2 * PacketSize] == 0x47)
            {
                return body[offset..];
            }
        }

        return body;
    }

    public static long? FirstPts(ReadOnlySpan<byte> body)
    {
        for (var start = 0; start + PacketSize <= body.Length; start += PacketSize)
        {
            var packet = body.Slice(start, PacketSize);
            if (packet[0] != 0x47 || !StartsUnit(packet)) continue;
            var payload = PayloadOffset(packet);
            if (payload < 0 || !IsPesHeader(packet[payload..])) continue;
            if ((packet[payload + 7] >> 6) >= 2) return ReadTimestamp(packet[(payload + 9)..]);
        }

        return null;
    }

    /// <summary>Moves PTS, DTS and PCR back by <paramref name="offset"/> so the stream starts at the playlist's zero.</summary>
    public static byte[] Rebase(ReadOnlySpan<byte> body, long offset)
    {
        var output = body.ToArray();
        if (offset == 0 || output.Length < PacketSize || output[0] != 0x47) return output;

        for (var start = 0; start + PacketSize <= output.Length; start += PacketSize)
        {
            var packet = output.AsSpan(start, PacketSize);
            var adaptation = (packet[3] >> 4) & 0x03;
            if (adaptation is 2 or 3 && packet[4] >= 7 && (packet[5] & 0x10) != 0) RebasePcr(packet[6..12], offset);

            // A PES header only exists where a payload unit starts. Later packets
            // carry audio or video bytes that can look like one.
            if (!StartsUnit(packet)) continue;
            var payload = PayloadOffset(packet);
            if (payload < 0 || !IsPesHeader(packet[payload..])) continue;

            var flags = packet[payload + 7] >> 6;
            if (flags >= 2) Shift(packet.Slice(payload + 9, 5), offset);
            if (flags == 3 && payload + 19 <= PacketSize) Shift(packet.Slice(payload + 14, 5), offset);
        }

        return output;
    }

    public static long ReadTimestamp(ReadOnlySpan<byte> data) =>
        (long)((data[0] >> 1) & 0x07) << 30
        | (long)data[1] << 22
        | (long)((data[2] >> 1) & 0x7F) << 15
        | (long)data[3] << 7
        | (long)((data[4] >> 1) & 0x7F);

    public static void WriteTimestamp(Span<byte> data, long value)
    {
        value = Math.Max(0, value);
        data[0] = (byte)((data[0] & 0xF0) | (int)(((value >> 30) & 0x07) << 1) | 1);
        data[1] = (byte)(value >> 22);
        data[2] = (byte)((((value >> 15) & 0x7F) << 1) | 1);
        data[3] = (byte)(value >> 7);
        data[4] = (byte)(((value & 0x7F) << 1) | 1);
    }

    private static bool StartsUnit(ReadOnlySpan<byte> packet) => (packet[1] & 0x40) != 0;

    // Offset of a payload long enough to hold a PES header with a timestamp, or -1.
    private static int PayloadOffset(ReadOnlySpan<byte> packet)
    {
        var adaptation = (packet[3] >> 4) & 0x03;
        if (adaptation is not (1 or 3)) return -1;
        var offset = adaptation == 3 ? 5 + packet[4] : 4;
        return offset + 14 <= PacketSize ? offset : -1;
    }

    private static bool IsPesHeader(ReadOnlySpan<byte> payload) => payload[0] == 0 && payload[1] == 0 && payload[2] == 1;

    private static void Shift(Span<byte> timestamp, long offset) => WriteTimestamp(timestamp, ReadTimestamp(timestamp) - offset);

    private static void RebasePcr(Span<byte> pcr, long offset)
    {
        var baseValue = (long)pcr[0] << 25 | (long)pcr[1] << 17 | (long)pcr[2] << 9 | (long)pcr[3] << 1 | (long)(pcr[4] >> 7);
        var extension = ((pcr[4] & 0x01) << 8) | pcr[5];
        baseValue = Math.Max(0, baseValue - offset);
        pcr[0] = (byte)(baseValue >> 25);
        pcr[1] = (byte)(baseValue >> 17);
        pcr[2] = (byte)(baseValue >> 9);
        pcr[3] = (byte)(baseValue >> 1);
        pcr[4] = (byte)(((baseValue & 0x01) << 7) | (long)((extension >> 8) & 0x01));
        pcr[5] = (byte)extension;
    }
}
