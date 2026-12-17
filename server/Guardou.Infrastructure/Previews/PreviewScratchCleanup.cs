using Guardou.Infrastructure.Storage;

namespace Guardou.Infrastructure.Previews;

public sealed class PreviewScratchCleanup
{
    private readonly string _root;

    internal PreviewScratchCleanup(StoragePaths paths)
    {
        _root = paths.TemporaryDirectory;
    }

    public void Run()
    {
        DirectoryInfo root = new(_root);
        if (!root.Exists || root.LinkTarget is not null || root.Parent?.LinkTarget is not null)
        {
            return;
        }

        foreach (DirectoryInfo directory in root.EnumerateDirectories())
        {
            if (Guid.TryParseExact(directory.Name, "N", out Guid id)
                && directory.Name == id.ToString("N")
                && directory.LinkTarget is null)
            {
                directory.Delete(recursive: true);
            }
        }
    }
}
