using Guardou.Domain.Users;

namespace Guardou.Application.Quotas;

public interface IStorageQuotaStore
{
    Task<string> AccountIdAsync(string treeId, CancellationToken cancellationToken);

    Task<StorageQuota> FindAsync(string ownerId, CancellationToken cancellationToken);
}
