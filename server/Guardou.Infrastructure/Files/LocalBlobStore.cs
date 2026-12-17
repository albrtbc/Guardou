using Guardou.Application.Files;
using Guardou.Domain.Files;
using Guardou.Infrastructure.Encryption;
using Guardou.Infrastructure.Storage;

namespace Guardou.Infrastructure.Files;

internal sealed class LocalBlobStore(StoragePaths paths) : IBlobStore
{
    private const string PartialSuffix = ".part";
    private const int BufferSize = 81920;

    public Task<long> WriteAsync(string key, Stream content, DateTimeOffset modified, ContentKey? encryption, CancellationToken cancellationToken)
    {
        return WriteAsync(key, content, modified, encryption, replace: false, cancellationToken);
    }

    public async Task CopyAsync(StoredBlob source, StoredBlob target, CancellationToken cancellationToken)
    {
        DateTime modified = File.GetLastWriteTimeUtc(PathOf(source.Key));
        await using Stream content = OpenRead(source);
        await WriteAsync(target.Key, content, modified, target.Encryption, replace: true, cancellationToken);
    }

    private async Task<long> WriteAsync(
        string key,
        Stream content,
        DateTimeOffset modified,
        ContentKey? encryption,
        bool replace,
        CancellationToken cancellationToken)
    {
        string path = PathOf(key);
        string partial = path + PartialSuffix;
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? paths.FilesDirectory);
        try
        {
            await using (FileStream target = CreateFile(partial))
            {
                await WriteContentAsync(content, target, encryption, cancellationToken);
            }

            File.SetLastWriteTimeUtc(partial, modified.UtcDateTime);
            File.Move(partial, path, replace);
            return new FileInfo(path).Length;
        }
        catch
        {
            File.Delete(partial);
            throw;
        }
    }

    public Stream OpenRead(StoredBlob blob)
    {
        FileStream content = OpenFile(PathOf(blob.Key));
        return blob.Encryption is { } key ? ContentCipher.OpenRead(content, key) : content;
    }

    public bool Exists(string key)
    {
        return File.Exists(PathOf(key));
    }

    public void Delete(string key)
    {
        string path = PathOf(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public long EncryptedLength(long length)
    {
        return ContentCipher.EncryptedLength(length);
    }

    public long TotalBytes()
    {
        Directory.CreateDirectory(paths.FilesDirectory);
        return new DriveInfo(Path.GetFullPath(paths.FilesDirectory)).TotalSize;
    }

    public string PathOf(string key)
    {
        return SafePathResolver.Resolve(paths.FilesDirectory, key)
            ?? throw new InvalidOperationException($"The storage key '{key}' leaves the files directory.");
    }

    private static Task WriteContentAsync(Stream content, Stream target, ContentKey? encryption, CancellationToken cancellationToken)
    {
        return encryption is { } key
            ? ContentCipher.EncryptAsync(content, target, key, cancellationToken)
            : content.CopyToAsync(target, BufferSize, cancellationToken);
    }

    private static FileStream CreateFile(string path)
    {
        return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
    }

    private static FileStream OpenFile(string path)
    {
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.Asynchronous);
    }
}
