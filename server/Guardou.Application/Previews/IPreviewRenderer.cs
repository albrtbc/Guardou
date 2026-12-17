using Guardou.Application.Files;
using Guardou.Domain.Previews;

namespace Guardou.Application.Previews;

public interface IPreviewRenderer
{
    bool Supports(string fileName);

    Task<IReadOnlyDictionary<PreviewSize, byte[]>> RenderAsync(StoredBlob blob, string fileName, CancellationToken cancellationToken);
}
