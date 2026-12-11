namespace Guardou.Application.Spaces;

public sealed class SpaceForbiddenException() : Exception("Only the owner of the space can do this.");
