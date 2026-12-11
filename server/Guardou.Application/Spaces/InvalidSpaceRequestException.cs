namespace Guardou.Application.Spaces;

public sealed class InvalidSpaceRequestException(string message) : Exception(message);
