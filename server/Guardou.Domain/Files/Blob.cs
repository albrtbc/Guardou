namespace Guardou.Domain.Files;

public sealed class Blob
{
    private Blob(string key, string ownerId, long size, byte[]? hash)
    {
        Key = key;
        OwnerId = ownerId;
        Size = size;
        Hash = hash;
    }

    public string Key { get; private set; }

    public string OwnerId { get; private set; }

    public long Size { get; private set; }

    public byte[]? Hash { get; private set; }

    public static Blob Create(string key, long size, byte[]? hash)
    {
        return new Blob(key, StorageKey.OwnerOf(key), size, hash);
    }

    public void Identify(byte[] hash)
    {
        Hash = hash;
    }
}
