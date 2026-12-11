namespace Guardou.Domain.Spaces;

public static class SpaceColors
{
    public const int MaximumLength = 16;

    public const string Default = "blue";

    public static readonly IReadOnlyList<string> All =
    [
        "blue",
        "indigo",
        "purple",
        "pink",
        "red",
        "orange",
        "yellow",
        "lime",
        "green",
        "teal",
        "cyan",
        "brown",
        "gray",
    ];

    public static bool IsValid(string color)
    {
        return All.Contains(color, StringComparer.Ordinal);
    }
}
