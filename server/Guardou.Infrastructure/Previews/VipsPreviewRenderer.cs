using Guardou.Application.Files;
using Guardou.Application.Previews;
using Guardou.Domain.Files;
using Guardou.Domain.Previews;
using Guardou.Infrastructure.Files;
using Guardou.Infrastructure.Storage;
using NetVips;

namespace Guardou.Infrastructure.Previews;

internal sealed class VipsPreviewRenderer(IEnumerable<IImageSource> sources, LocalBlobStore blobs, StoragePaths paths) : IPreviewRenderer
{
    private const int Quality = 80;
    private const string OrientationField = "orientation";
    private const string SourceName = "source";

    private readonly IImageSource[] _sources = sources.ToArray();

    static VipsPreviewRenderer()
    {
        VipsDefaults.Apply();
    }

    public bool Supports(string fileName)
    {
        return SourceFor(fileName) is not null;
    }

    public async Task<IReadOnlyDictionary<PreviewSize, byte[]>> RenderAsync(
        StoredBlob blob,
        string fileName,
        CancellationToken cancellationToken)
    {
        string extension = ItemName.Extension(fileName);
        IImageSource source = SourceFor(fileName) ?? throw new InvalidDataException($"The file '{fileName}' has no preview.");
        if (blob.Encryption is null)
        {
            return Render(await source.ReadAsync(blobs.PathOf(blob.Key), extension, cancellationToken), cancellationToken);
        }

        using ScratchDirectory scratch = new(paths.TemporaryDirectory);
        string path = scratch.Combine($"{SourceName}.{extension}");
        await using (Stream content = blobs.OpenRead(blob))
        {
            await using FileStream target = File.Create(path);
            await content.CopyToAsync(target, cancellationToken);
        }

        return Render(await source.ReadAsync(path, extension, cancellationToken), cancellationToken);
    }

    private IImageSource? SourceFor(string fileName)
    {
        string extension = ItemName.Extension(fileName);
        return _sources.FirstOrDefault(source => source.Supports(extension));
    }

    private static Dictionary<PreviewSize, byte[]> Render(SourceImage image, CancellationToken cancellationToken)
    {
        Inspect(image);
        cancellationToken.ThrowIfCancellationRequested();
        using Image thumbnail = image.Thumbnail(PreviewSizes.All.Max(PreviewSizes.MaximumEdge));
        using Image decoded = thumbnail.CopyMemory();
        using Image oriented = Orient(decoded, image.Orientation);
        return PreviewSizes.All.ToDictionary(size => size, size => Encode(oriented, size));
    }

    private static void Inspect(SourceImage image)
    {
        try
        {
            using Image header = image.OpenHeader();
            ImageGuard.Check(header, image.Extension);
        }
        catch (VipsException exception)
        {
            throw new InvalidDataException($"The file is not a valid '.{image.Extension}' image, or its format is not allowed.", exception);
        }
    }

    private static byte[] Encode(Image image, PreviewSize size)
    {
        int edge = PreviewSizes.MaximumEdge(size);
        using Image thumbnail = image.ThumbnailImage(edge, height: edge, size: Enums.Size.Down);
        return thumbnail.WebpsaveBuffer(q: Quality, keep: Enums.ForeignKeep.None);
    }

    private static Image Orient(Image image, int orientation)
    {
        if (orientation == TiffOrientation.Normal)
        {
            return image.Copy();
        }

        using Image tagged = image.Mutate(mutable => mutable.Set(GValue.GIntType, OrientationField, orientation));
        return tagged.Autorot();
    }
}
