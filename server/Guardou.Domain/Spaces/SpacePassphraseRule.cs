namespace Guardou.Domain.Spaces;

public static class SpacePassphraseRule
{
    public const int MinimumLength = 8;

    public const int MaximumLength = 1024;

    public static bool IsValid(string passphrase)
    {
        return passphrase.Length is >= MinimumLength and <= MaximumLength;
    }
}
