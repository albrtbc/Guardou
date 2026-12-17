using Guardou.Domain.Files;

namespace Guardou.Application.Files;

public interface IContentHasher
{
    Task<byte[]> HashAsync(Stream content, ContentKey? encryption, CancellationToken cancellationToken);
}
