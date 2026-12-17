using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

public sealed record SpaceSummary(string Id, string Name, string Icon, string Color, bool Encrypted)
{
    internal static SpaceSummary Of(Space space)
    {
        return new SpaceSummary(space.Id, space.Name, space.Icon, space.Color, space.IsEncrypted);
    }
}
