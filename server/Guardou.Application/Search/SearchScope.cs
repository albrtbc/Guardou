namespace Guardou.Application.Search;

public sealed record SearchScope(
    IReadOnlyCollection<Guid> Subtrees,
    IReadOnlyCollection<Guid> Excluded,
    IReadOnlyCollection<Guid>? Starred);
