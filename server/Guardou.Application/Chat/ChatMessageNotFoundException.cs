namespace Guardou.Application.Chat;

public sealed class ChatMessageNotFoundException(long id) : Exception($"The message '{id}' does not exist.");
