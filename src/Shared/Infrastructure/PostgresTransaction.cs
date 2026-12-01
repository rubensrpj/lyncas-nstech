using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Nstech.Shared.Core.Results;

namespace Nstech.Shared.Infrastructure;

public sealed class PostgresTransaction(DbContext primaryContext, params DbContext[] participantContexts)
{
    public async Task<Error?> ExecuteAsync(
        Func<CancellationToken, Task<Error?>> operation, CancellationToken cancellationToken,
        IsolationLevel isolation = IsolationLevel.ReadCommitted)
    {
        var connection = primaryContext.Database.GetDbConnection();
        if (participantContexts.Any(context => !ReferenceEquals(context.Database.GetDbConnection(), connection)))
            throw new InvalidOperationException("Transaction participants must share the same database connection.");

        await using var transaction = await primaryContext.Database.BeginTransactionAsync(isolation, cancellationToken);
        var dbTransaction = transaction.GetDbTransaction();
        var enlistments = new List<IDbContextTransaction>(participantContexts.Length);
        var committed = false;

        try
        {
            foreach (var context in participantContexts)
            {
                var enlistment = await context.Database.UseTransactionAsync(dbTransaction, cancellationToken);
                enlistments.Add(enlistment!);
            }

            var error = await operation(cancellationToken);
            if (error is not null)
                return error;

            await transaction.CommitAsync(cancellationToken);
            committed = true;
            return null;
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConcurrencyConflictException(exception);
        }
        finally
        {
            if (!committed)
            {
                primaryContext.ChangeTracker.Clear();
                foreach (var context in participantContexts)
                    context.ChangeTracker.Clear();
            }

            for (var index = enlistments.Count - 1; index >= 0; index--)
                await enlistments[index].DisposeAsync();
        }
    }
}
