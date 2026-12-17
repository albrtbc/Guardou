using System.Globalization;
using Guardou.Domain.Spaces;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Guardou.Infrastructure.Persistence;

internal sealed class SpaceKeyEnvelopeConverter() : ValueConverter<SpaceKeyEnvelope, string>(
    envelope => Format(envelope),
    text => Parse(text))
{
    public const int MaximumLength = 256;

    private const string Algorithm = "pbkdf2-sha256";
    private const char Separator = '$';

    private static string Format(SpaceKeyEnvelope envelope)
    {
        return string.Join(
            Separator,
            Algorithm,
            envelope.Iterations.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(envelope.Salt),
            Convert.ToBase64String(envelope.WrappedKey));
    }

    private static SpaceKeyEnvelope Parse(string text)
    {
        string[] parts = text.Split(Separator);
        return parts is [Algorithm, var iterations, var salt, var wrappedKey]
            ? new SpaceKeyEnvelope(
                int.Parse(iterations, CultureInfo.InvariantCulture),
                Convert.FromBase64String(salt),
                Convert.FromBase64String(wrappedKey))
            : throw new FormatException("The space key envelope is not valid.");
    }
}
