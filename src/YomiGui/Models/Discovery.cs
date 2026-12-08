namespace YomiGui.Models;

// The anime half of Yomi Recommends: all-time and seasonal rankings.

/// <summary>A broadcast season: Winter is January to March, Fall is October to December.</summary>
public sealed record Season(string Name, int Year)
{
    private static readonly string[] Names = ["WINTER", "SPRING", "SUMMER", "FALL"];

    public static Season From(DateOnly day) => new(Names[(day.Month - 1) / 3], day.Year);

    public Season Shift(int offset)
    {
        var position = Year * 4 + Array.IndexOf(Names, Name) + offset;
        return new Season(Names[position % 4], position / 4);
    }

    public string Label => $"{Name[0]}{Name[1..].ToLowerInvariant()} {Year}";
}

public sealed record RankingSort(string Key, string Label, IReadOnlyList<string> AniList)
{
    public static readonly IReadOnlyList<RankingSort> All =
    [
        new("score", "Score", ["SCORE_DESC", "POPULARITY_DESC"]),
        new("popularity", "Popularity", ["POPULARITY_DESC"]),
        new("trending", "Trending", ["TRENDING_DESC", "POPULARITY_DESC"]),
        new("favourites", "Favourites", ["FAVOURITES_DESC"]),
    ];

    public static RankingSort? Find(string? key) => All.FirstOrDefault(sort => sort.Key == key);
}

/// <summary>One browsable ranking: every year, or a single season.</summary>
public sealed record RankingView(string Key, string Label, string DefaultSort, Season? Season)
{
    public const string AllTime = "all";
    public const string Current = "now";
    public const string Next = "next1";

    public static IReadOnlyList<RankingView> For(DateOnly today)
    {
        var current = Models.Season.From(today);
        RankingView At(string key, int offset)
        {
            var season = current.Shift(offset);
            // Finished seasons have settled scores; current and coming ones are better ranked by interest.
            return new RankingView(key, offset == 0 ? $"Now: {season.Label}" : season.Label, offset < 0 ? "score" : "popularity", season);
        }

        return [new(AllTime, "All Time", "score", null), At("prev2", -2), At("prev1", -1), At(Current, 0), At(Next, 1), At("next2", 2)];
    }

    /// <summary>The named view; an unknown name gets the current season.</summary>
    public static RankingView Find(string? key, DateOnly today)
    {
        var views = For(today);
        return views.FirstOrDefault(view => view.Key == key) ?? views.First(view => view.Key == Current);
    }
}

/// <summary>One page of a ranking. The warning is set when saved results stand in for fresh ones.</summary>
public sealed record RankingPage(IReadOnlyList<AnimeInfo> Items, bool HasNext, string? Warning = null)
{
    /// <summary>How many titles one ranking page holds.</summary>
    public const int Size = 24;
}
