using Guardou.Application.Notifications;
using Guardou.Domain.Files;
using Guardou.Domain.Notifications;
using Guardou.Domain.Shares;
using Microsoft.EntityFrameworkCore;

namespace Guardou.Infrastructure.Persistence;

internal sealed class EfNotificationStore(AppDbContext context) : INotificationStore
{
    private DbSet<Notification> Notifications => context.Set<Notification>();

    public async Task<IReadOnlyList<NotificationRecord>> ListAsync(string userId, int limit, CancellationToken cancellationToken)
    {
        List<Notification> notifications = await Notifications
            .AsNoTracking()
            .Where(notification => notification.UserId == userId)
            .OrderByDescending(notification => notification.Created)
            .ThenByDescending(notification => notification.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
        List<Guid> itemIds = notifications.Select(notification => notification.ItemId).OfType<Guid>().Distinct().ToList();
        Dictionary<Guid, NotificationItem> items = await context.Set<Item>()
            .AsNoTracking()
            .Where(item => itemIds.Contains(item.Id)
                && item.Trashed == null
                && context.Set<DirectShare>().Any(share => share.ItemId == item.Id && share.UserId == userId))
            .Select(item => new { item.Id, item.Name, item.Kind })
            .ToDictionaryAsync(item => item.Id, item => new NotificationItem(ItemId.Format(item.Id), item.Name, item.Kind), cancellationToken);
        return notifications
            .Select(notification => new NotificationRecord(
                notification,
                notification.ItemId is { } itemId ? items.GetValueOrDefault(itemId) : null))
            .ToList();
    }

    public Task<bool> HasUpdateAsync(string userId, string version, CancellationToken cancellationToken)
    {
        return Notifications.AnyAsync(
            notification => notification.UserId == userId && notification.Kind == NotificationKind.UpdateAvailable && notification.Version == version,
            cancellationToken);
    }

    public Task MarkAllReadAsync(string userId, CancellationToken cancellationToken)
    {
        return Notifications
            .Where(notification => notification.UserId == userId && !notification.Read)
            .ExecuteUpdateAsync(setters => setters.SetProperty(notification => notification.Read, true), cancellationToken);
    }

    public Task DeleteAllAsync(string userId, CancellationToken cancellationToken)
    {
        return Notifications.Where(notification => notification.UserId == userId).ExecuteDeleteAsync(cancellationToken);
    }

    public void Add(Notification notification)
    {
        Notifications.Add(notification);
    }

    public Task SaveAsync(CancellationToken cancellationToken)
    {
        return context.SaveChangesAsync(cancellationToken);
    }
}
