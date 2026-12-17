using Guardou.Application.Files;
using Guardou.Application.Persistence;
using Guardou.Application.Settings;
using Guardou.Application.Uploads;
using Guardou.Domain.Files;
using Guardou.Domain.Settings;

namespace Guardou.Application.Quotas;

internal sealed class StorageReservations(
    IStorageQuotaStore quotas,
    StorageQuotaLocks locks,
    StorageWrites writes,
    IStorageCapacity capacity,
    IUploadStore uploads,
    IUploadContent content,
    IItemStore items,
    IWriteTransactions transactions,
    EffectiveSettings<ServerSettings> settings)
{
    public async Task<T> ReserveAsync<T>(string ownerId, long bytes, Func<Task<T>> work, CancellationToken cancellationToken)
    {
        string accountId = await quotas.AccountIdAsync(ownerId, cancellationToken);
        SemaphoreSlim ownerLock = locks.For(accountId);
        await ownerLock.WaitAsync(cancellationToken);
        try
        {
            if (!(await quotas.FindAsync(accountId, cancellationToken)).Permits(bytes))
            {
                throw new QuotaExceededException();
            }

            await TrackWriteAsync(bytes, cancellationToken);
            try
            {
                return await work();
            }
            finally
            {
                writes.Remove(bytes);
            }
        }
        finally
        {
            ownerLock.Release();
        }
    }

    public async Task<T> PlaceCopyAsync<T>(
        string treeId,
        Func<Func<long, long, Task>, Task<T>> place,
        CancellationToken cancellationToken)
    {
        string accountId = await quotas.AccountIdAsync(treeId, cancellationToken);
        SemaphoreSlim ownerLock = locks.For(accountId);
        long tracked = 0;

        async Task AdmitAsync(long logicalBytes, long diskBytes)
        {
            if (!(await quotas.FindAsync(accountId, cancellationToken)).Permits(logicalBytes))
            {
                throw new QuotaExceededException();
            }

            await TrackWriteAsync(diskBytes, cancellationToken);
            tracked = diskBytes;
        }

        await ownerLock.WaitAsync(cancellationToken);
        try
        {
            return await transactions.RunAsync(async () =>
            {
                if (await quotas.AccountIdAsync(treeId, cancellationToken) != accountId)
                {
                    throw new ItemChangedException();
                }

                return await place(AdmitAsync);
            }, cancellationToken);
        }
        finally
        {
            writes.Remove(tracked);
            ownerLock.Release();
        }
    }

    public async Task WriteAsync(long bytes, Func<Task> write, CancellationToken cancellationToken)
    {
        await TrackWriteAsync(bytes, cancellationToken);
        try
        {
            await write();
        }
        finally
        {
            writes.Remove(bytes);
        }
    }

    public async Task<bool> HasRoomToWriteAsync(long bytes, CancellationToken cancellationToken)
    {
        return capacity.AvailableBytes() - await ReserveBytesAsync(cancellationToken) >= bytes;
    }

    public async Task<long> FreeBytesAsync(CancellationToken cancellationToken)
    {
        return Math.Max(0, capacity.AvailableBytes() - await ReserveBytesAsync(cancellationToken));
    }

    private async Task TrackWriteAsync(long bytes, CancellationToken cancellationToken)
    {
        await writes.Gate.WaitAsync(cancellationToken);
        try
        {
            long taken = writes.InFlight + await PendingUploadBytesAsync(cancellationToken) + await items.PendingCopyBytesAsync(cancellationToken);
            if (capacity.AvailableBytes() - await ReserveBytesAsync(cancellationToken) - taken < bytes)
            {
                throw new InsufficientStorageException();
            }

            writes.Add(bytes);
        }
        finally
        {
            writes.Gate.Release();
        }
    }

    private async Task<long> PendingUploadBytesAsync(CancellationToken cancellationToken)
    {
        long pending = 0;
        foreach (UploadSize upload in await uploads.SizesAsync(cancellationToken))
        {
            pending += Math.Max(0, upload.Size - await content.WrittenBytesAsync(upload.Id, cancellationToken));
        }

        return pending;
    }

    private async Task<long> ReserveBytesAsync(CancellationToken cancellationToken)
    {
        return StoragePolicy.BytesOf((await settings.GetAsync(cancellationToken)).MinFreeSpaceMb);
    }
}
