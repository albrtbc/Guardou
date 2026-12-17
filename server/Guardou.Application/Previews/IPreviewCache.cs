using Guardou.Domain.Files;
using Guardou.Domain.Previews;

namespace Guardou.Application.Previews;

public interface IPreviewCache
{
    bool Contains(string ownerId, Guid itemId);

    Stream? TryOpen(string ownerId, Guid itemId, PreviewSize size, ContentKey? encryption);

    Task WriteAsync(string ownerId, Guid itemId, PreviewSize size, byte[] content, ContentKey? encryption, CancellationToken cancellationToken);

    void Delete(string ownerId, Guid itemId);

    void DeleteOwner(string ownerId);
}
