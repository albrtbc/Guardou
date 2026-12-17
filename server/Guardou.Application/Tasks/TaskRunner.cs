using Guardou.Domain.Tasks;
using Microsoft.Extensions.DependencyInjection;

namespace Guardou.Application.Tasks;

public sealed class TaskRunner
{
    private readonly ITaskStore _store;
    private readonly IServiceScopeFactory _scopes;
    private readonly TaskSignal _signal;
    private readonly TimeProvider _time;

    internal TaskRunner(ITaskStore store, IServiceScopeFactory scopes, TaskSignal signal, TimeProvider time)
    {
        _store = store;
        _scopes = scopes;
        _signal = signal;
        _time = time;
    }

    public async Task<ClaimedTask?> ClaimNextAsync(IReadOnlyCollection<TaskKind> kinds, CancellationToken cancellationToken)
    {
        while (await _store.NextPendingAsync(kinds, cancellationToken) is { } task)
        {
            if (await _store.TryStartAsync(task.Id, _time.GetUtcNow(), cancellationToken))
            {
                return task;
            }
        }

        return null;
    }

    public async Task RunAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await _store.FindAsync(id, CancellationToken.None) is not { } task)
        {
            return;
        }

        try
        {
            await using AsyncServiceScope scope = _scopes.CreateAsyncScope();
            ITaskHandler handler = scope.ServiceProvider.GetServices<ITaskHandler>().Single(candidate => candidate.Kind == task.Kind);
            await handler.ExecuteAsync(task, cancellationToken);
            _store.Remove(task);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            await _store.ReleaseAsync(task.Id, _time.GetUtcNow(), CancellationToken.None);
            _signal.Notify();
        }
        catch (Exception exception)
        {
            task.Fail(exception.Message, _time.GetUtcNow());
        }

        await _store.SaveAsync(CancellationToken.None);
    }

    public async Task RecoverAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = _time.GetUtcNow();
        await _store.ResetAsync(TaskKind.Copy, TaskState.Running, now, cancellationToken);
        await _store.FailAsync(TaskState.Running, QueuedTask.InterruptedError, now, cancellationToken);
    }
}
