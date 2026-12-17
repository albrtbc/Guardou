namespace Guardou.Domain.Spaces;

public sealed record SpaceKeyEnvelope(int Iterations, byte[] Salt, byte[] WrappedKey);
