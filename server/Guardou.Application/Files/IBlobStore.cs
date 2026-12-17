using Guardou.Domain.Files;

namespace Guardou.Application.Files;

public interface IBlobStore
{
    Task<long> WriteAsync(string key, Stream content, DateTimeOffset modified, ContentKey? encryption, CancellationToken cancellationToken);

    Task CopyAsync(StoredBlob source, StoredBlob target, CancellationToken cancellationToken);

    Stream OpenRead(StoredBlob blob);

    bool Exists(string key);

    void Delete(string key);

    long EncryptedLength(long length);

    long TotalBytes();
}
