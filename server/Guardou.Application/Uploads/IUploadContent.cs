using Guardou.Application.Files;

namespace Guardou.Application.Uploads;

public interface IUploadContent
{
    Task<string> CreateAsync(long size, CancellationToken cancellationToken);

    Task<long> WrittenBytesAsync(string id, CancellationToken cancellationToken);

    Task<bool> IsCompleteAsync(string id, CancellationToken cancellationToken);

    Stream OpenRead(string id);

    Task MoveToBlobAsync(string id, StoredBlob blob, DateTimeOffset modified, CancellationToken cancellationToken);

    Task DeleteAsync(string id, CancellationToken cancellationToken);

    Task RemoveExpiredAsync(CancellationToken cancellationToken);
}
