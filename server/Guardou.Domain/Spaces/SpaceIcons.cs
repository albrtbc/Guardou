namespace Guardou.Domain.Spaces;

public static class SpaceIcons
{
    public const int MaximumLength = 32;

    public static readonly IReadOnlyList<string> All =
    [
        "folder",
        "people",
        "home",
        "briefcase",
        "building",
        "book",
        "document",
        "image",
        "video",
        "music",
        "camera",
        "code",
        "database",
        "archive",
        "box",
        "star",
        "heart",
        "rocket",
        "lightbulb",
        "globe",
        "airplane",
        "vehicle",
        "game",
        "paint",
        "hat",
        "money",
        "cart",
        "gift",
        "calendar",
        "chat",
        "shield",
        "beaker",
        "leaf",
        "pet",
        "food",
        "sport",
    ];

    public static bool IsValid(string icon)
    {
        return All.Contains(icon, StringComparer.Ordinal);
    }
}
