using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

internal sealed record SealedKey(ContentKey Key, SpaceKeyEnvelope Envelope);
