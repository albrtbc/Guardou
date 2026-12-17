using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

internal sealed class SpaceKeys(ISpaceKeyProtector protector)
{
    public SealedKey Create(string passphrase)
    {
        ContentKey key = ContentKey.Generate();
        return new SealedKey(key, Seal(key, passphrase));
    }

    public SpaceKeyEnvelope Seal(ContentKey key, string passphrase)
    {
        return SpacePassphraseRule.IsValid(passphrase)
            ? protector.Protect(key, passphrase)
            : throw new InvalidSpaceRequestException(
                $"The passphrase must have {SpacePassphraseRule.MinimumLength} to {SpacePassphraseRule.MaximumLength} characters.");
    }

    public ContentKey Open(Space space, string passphrase)
    {
        SpaceKeyEnvelope envelope = space.KeyEnvelope ?? throw new InvalidSpaceRequestException("The space is not encrypted.");
        return protector.TryUnprotect(envelope, passphrase) ?? throw new WrongPassphraseException();
    }
}
