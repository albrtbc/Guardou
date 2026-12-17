namespace Guardou.Application.Files;

internal sealed class BlobLocks
{
    private readonly SemaphoreSlim[] _stripes = Enumerable.Range(0, 256).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public async Task<IDisposable> AcquireAsync(BlobReference reference, CancellationToken cancellationToken)
    {
        int first = Stripe(reference.Key);
        int second = reference.Source is null ? first : Stripe(reference.Source);
        if (first > second)
        {
            (first, second) = (second, first);
        }

        await _stripes[first].WaitAsync(cancellationToken);
        try
        {
            SemaphoreSlim? other = first == second ? null : _stripes[second];
            if (other is not null)
            {
                await other.WaitAsync(cancellationToken);
            }

            return new Lease(_stripes[first], other);
        }
        catch
        {
            _stripes[first].Release();
            throw;
        }
    }

    private int Stripe(string key)
    {
        return (StringComparer.Ordinal.GetHashCode(key) & int.MaxValue) % _stripes.Length;
    }

    private sealed class Lease(SemaphoreSlim first, SemaphoreSlim? second) : IDisposable
    {
        public void Dispose()
        {
            second?.Release();
            first.Release();
        }
    }
}
