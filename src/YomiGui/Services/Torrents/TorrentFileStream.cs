namespace YomiGui.Services.Torrents;

/// <summary>An open stream over one file of a torrent.</summary>
public sealed record TorrentFileStream(Stream Stream, string FileName);
