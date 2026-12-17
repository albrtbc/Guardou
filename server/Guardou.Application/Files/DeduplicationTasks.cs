using Guardou.Application.Tasks;
using Guardou.Domain.Tasks;

namespace Guardou.Application.Files;

public sealed class DeduplicationTasks : ITaskProducer
{
    private readonly IBlobCatalog _catalog;
    private readonly ITaskStore _tasks;
    private readonly TaskSignal _signal;
    private readonly TimeProvider _time;

    internal DeduplicationTasks(IBlobCatalog catalog, ITaskStore tasks, TaskSignal signal, TimeProvider time)
    {
        _catalog = catalog;
        _tasks = tasks;
        _signal = signal;
        _time = time;
    }

    public TaskKind Kind => TaskKind.Deduplication;

    public async Task EnqueueAllAsync(CancellationToken cancellationToken)
    {
        await _tasks.ResetAsync(Kind, TaskState.Failed, _time.GetUtcNow(), cancellationToken);
        await EnqueueAsync(missingOnly: false, cancellationToken);
    }

    public Task EnqueueMissingAsync(CancellationToken cancellationToken)
    {
        return EnqueueAsync(missingOnly: true, cancellationToken);
    }

    private async Task EnqueueAsync(bool missingOnly, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> itemIds = await _catalog.UnidentifiedFileIdsAsync(missingOnly, cancellationToken);
        if (itemIds.Count == 0)
        {
            return;
        }

        await _tasks.EnqueueAsync(Kind, itemIds, TaskPriority.Low, _time.GetUtcNow(), cancellationToken);
        _signal.Notify();
    }
}
