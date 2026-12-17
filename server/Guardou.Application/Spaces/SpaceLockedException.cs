namespace Guardou.Application.Spaces;

public sealed class SpaceLockedException(string spaceId) : Exception("The space is locked. Unlock it with the passphrase.")
{
    public const string Code = "spaceLocked";

    public string SpaceId { get; } = spaceId;
}
