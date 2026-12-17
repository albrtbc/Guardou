namespace Guardou.Application.Spaces;

public sealed class WrongPassphraseException() : Exception("The passphrase is not correct.")
{
    public const string Code = "wrongPassphrase";
}
