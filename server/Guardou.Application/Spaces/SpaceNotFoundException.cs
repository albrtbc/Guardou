namespace Guardou.Application.Spaces;

public sealed class SpaceNotFoundException(string id) : Exception($"The space '{id}' does not exist.");
