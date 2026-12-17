using Guardou.Application.Chat;
using Guardou.Domain.Chat;
using Guardou.Domain.Files;
using Microsoft.EntityFrameworkCore;

namespace Guardou.Infrastructure.Persistence;

internal sealed class EfChatStore(AppDbContext context) : IChatStore
{
    private DbSet<ChatMessage> Messages => context.Set<ChatMessage>();

    private DbSet<ChatRead> Reads => context.Set<ChatRead>();

    public async Task<IReadOnlyList<ChatMessage>> PageAsync(string spaceId, long? before, int limit, CancellationToken cancellationToken)
    {
        return await Messages
            .Where(message => message.SpaceId == spaceId && (before == null || message.Id < before))
            .OrderByDescending(message => message.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<ChatMessage?> FindAsync(string spaceId, long id, CancellationToken cancellationToken)
    {
        return Messages.SingleOrDefaultAsync(message => message.Id == id && message.SpaceId == spaceId, cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> UnsharedUploadsAsync(ChatMessage message, Guid folderId, CancellationToken cancellationToken)
    {
        List<Guid> ids = message.Attachments.Select(attachment => attachment.ItemId).ToList();
        return await context.Set<Item>()
            .Where(item => item.OwnerId == message.SpaceId && item.ParentId == folderId && item.Kind == ItemKind.File && ids.Contains(item.Id))
            .Where(item => !context.Set<ChatAttachment>().Any(attachment => attachment.ItemId == item.Id && attachment.MessageId != message.Id))
            .ToListAsync(cancellationToken);
    }

    public Task<ChatRead?> FindReadAsync(string spaceId, string userId, CancellationToken cancellationToken)
    {
        return Reads.SingleOrDefaultAsync(read => read.SpaceId == spaceId && read.UserId == userId, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> UnreadCountsAsync(
        string userId,
        IReadOnlyCollection<string> spaceIds,
        CancellationToken cancellationToken)
    {
        if (spaceIds.Count == 0)
        {
            return new Dictionary<string, int>();
        }

        return await Messages
            .Where(message => spaceIds.Contains(message.SpaceId) && message.SenderId != userId)
            .Where(message => !Reads.Any(read => read.SpaceId == message.SpaceId && read.UserId == userId && read.LastRead >= message.Created))
            .GroupBy(message => message.SpaceId)
            .Select(group => new { SpaceId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.SpaceId, row => row.Count, cancellationToken);
    }

    public void Add(ChatMessage message)
    {
        Messages.Add(message);
    }

    public void Add(ChatRead read)
    {
        Reads.Add(read);
    }

    public void Remove(ChatMessage message)
    {
        Messages.Remove(message);
    }

    public Task SaveAsync(CancellationToken cancellationToken)
    {
        return context.SaveChangesAsync(cancellationToken);
    }
}
