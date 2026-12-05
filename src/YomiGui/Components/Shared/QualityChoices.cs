namespace YomiGui.Components.Shared;

/// <summary>The quality choices offered; a height picks the matching stream.</summary>
public static class QualityChoices
{
    private static readonly string[] Standard = ["best", "1080", "720", "480", "360", "worst"];

    public static IReadOnlyList<DropdownItem> For(string current) =>
        (Standard.Contains(current) ? Standard : [.. Standard, current])
            .Select(value => new DropdownItem(value, Label(value)))
            .ToList();

    public static string Label(string value) => value switch
    {
        "best" => "Best",
        "worst" => "Lowest",
        _ when int.TryParse(value, out _) => value + "p",
        _ => value,
    };
}
