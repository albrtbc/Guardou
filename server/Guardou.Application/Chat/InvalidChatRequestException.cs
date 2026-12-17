namespace Guardou.Application.Chat;

public sealed class InvalidChatRequestException(string message) : Exception(message);
