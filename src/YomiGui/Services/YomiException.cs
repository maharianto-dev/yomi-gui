namespace YomiGui.Services;

/// <summary>An error whose message is meant to be shown to the user.</summary>
public sealed class YomiException(string message) : Exception(message);
