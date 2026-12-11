namespace Guardou.Domain.Spaces;

public static class SpaceNameRule
{
    public const int MaximumLength = 100;

    public static string? TryNormalize(string name)
    {
        string normalized = name.Trim();
        return normalized.Length is > 0 and <= MaximumLength ? normalized : null;
    }
}
