using System.Text.Json.Serialization;

namespace YomiGui.Models;

/// <summary>Where the user is with an anime on their watchlist.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WatchStatus>))]
public enum WatchStatus
{
    Watching,
    Completed,
    Dropped,
}
