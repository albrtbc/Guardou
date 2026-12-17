using Guardou.Domain.Files;

namespace Guardou.Application.Chat;

public interface IMessageCipher
{
    string Seal(ContentKey key, string spaceId, string text);

    string Open(ContentKey key, string spaceId, string sealedText);
}
