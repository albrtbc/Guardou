using Guardou.Application.Persistence;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Guardou.Infrastructure.Persistence;

internal sealed partial class EfWriteTransactions(AppDbContext context, ItemChangeOutbox outbox, ILogger<EfWriteTransactions> logger) : IWriteTransactions
{
    public async Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
    {
        await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        T result = await work();
        await transaction.CommitAsync(cancellationToken);
        try
        {
            await outbox.FlushAsync(cancellationToken);
        }
        catch (Exception)
        {
            LogBroadcastFailed();
        }

        return result;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The write committed but the change notification failed.")]
    private partial void LogBroadcastFailed();
}
