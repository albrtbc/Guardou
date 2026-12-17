using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

public interface ISpaceKeyProtector
{
    SpaceKeyEnvelope Protect(ContentKey key, string passphrase);

    ContentKey? TryUnprotect(SpaceKeyEnvelope envelope, string passphrase);
}
