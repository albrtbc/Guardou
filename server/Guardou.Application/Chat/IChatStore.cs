using Guardou.Domain.Chat;

namespace Guardou.Application.Chat;

public interface IChatStore
{
    Task<IReadOnlyList<ChatMessage>> PageAsync(string spaceId, long? before, int limit, CancellationToken cancellationToken);

    Task<ChatMessage?> FindAsync(string spaceId, long id, CancellationToken cancellationToken);

    Task<ChatRead?> FindReadAsync(string spaceId, string userId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<string, int>> UnreadCountsAsync(string userId, IReadOnlyCollection<string> spaceIds, CancellationToken cancellationToken);

    void Add(ChatMessage message);

    void Add(ChatRead read);

    void Remove(ChatMessage message);

    Task SaveAsync(CancellationToken cancellationToken);
}
