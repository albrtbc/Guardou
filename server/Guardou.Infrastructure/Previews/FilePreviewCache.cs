using Guardou.Application.Previews;
using Guardou.Domain.Files;
using Guardou.Domain.Previews;
using Guardou.Infrastructure.Encryption;
using Guardou.Infrastructure.Files;
using Guardou.Infrastructure.Storage;

namespace Guardou.Infrastructure.Previews;

internal sealed class FilePreviewCache(StoragePaths paths) : IPreviewCache
{
    private const string Extension = ".webp";
    private const string PartialSuffix = ".part";

    public bool Contains(string ownerId, Guid itemId)
    {
        return PreviewSizes.All.All(size => File.Exists(PathOf(ownerId, itemId, size)));
    }

    public Stream? TryOpen(string ownerId, Guid itemId, PreviewSize size, ContentKey? encryption)
    {
        try
        {
            FileStream content = new(PathOf(ownerId, itemId, size), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return encryption is { } key ? ContentCipher.OpenRead(content, key) : content;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public async Task WriteAsync(
        string ownerId,
        Guid itemId,
        PreviewSize size,
        byte[] content,
        ContentKey? encryption,
        CancellationToken cancellationToken)
    {
        string path = PathOf(ownerId, itemId, size);
        string partial = path + PartialSuffix;
        Directory.CreateDirectory(OwnerDirectory(ownerId));
        try
        {
            byte[] stored = encryption is { } key ? await ContentCipher.EncryptAsync(content, key, cancellationToken) : content;
            await File.WriteAllBytesAsync(partial, stored, cancellationToken);
            File.Move(partial, path, overwrite: true);
        }
        catch
        {
            File.Delete(partial);
            throw;
        }
    }

    public void Delete(string ownerId, Guid itemId)
    {
        if (!Directory.Exists(OwnerDirectory(ownerId)))
        {
            return;
        }

        foreach (PreviewSize size in PreviewSizes.All)
        {
            File.Delete(PathOf(ownerId, itemId, size));
        }
    }

    public void DeleteOwner(string ownerId)
    {
        string directory = OwnerDirectory(ownerId);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private string PathOf(string ownerId, Guid itemId, PreviewSize size)
    {
        string fileName = $"{itemId:N}.{size.ToString().ToLowerInvariant()}{Extension}";
        return Path.Combine(OwnerDirectory(ownerId), fileName);
    }

    private string OwnerDirectory(string ownerId)
    {
        return SafePathResolver.Resolve(paths.ThumbsDirectory, ownerId)
            ?? throw new InvalidOperationException($"The owner '{ownerId}' leaves the preview directory.");
    }
}
