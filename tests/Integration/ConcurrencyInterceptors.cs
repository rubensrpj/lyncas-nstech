using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Nstech.Modules.Inventory.Infrastructure;
using Nstech.Modules.Orders.Domain.Orders;
using Nstech.Modules.Orders.Infrastructure.Persistence;

namespace Nstech.Integration.Tests;

internal sealed class ConcurrentSaves : SaveChangesInterceptor
{
    private readonly TaskCompletionSource bothArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int arrivals;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is InventoryDbContext inventory &&
            inventory.ChangeTracker.Entries().Any(entry => entry.State == EntityState.Modified))
        {
            if (Interlocked.Increment(ref arrivals) >= 2)
                bothArrived.TrySetResult();

            await bothArrived.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }

        return result;
    }
}

internal sealed class HoldNextOrderRead : DbCommandInterceptor
{
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int enabled;
    public Task Ready => ready.Task;
    public void Enable() => Interlocked.Exchange(ref enabled, 1);
    public void Release() => resume.TrySetResult();

    public override async ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is OrdersDbContext && command.CommandText.Contains("FROM ordering.orders", StringComparison.Ordinal) &&
            Interlocked.Exchange(ref enabled, 0) == 1)
        {
            ready.TrySetResult();
            await resume.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }

        return result;
    }
}

internal sealed class HoldNextStockRead : DbCommandInterceptor
{
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int enabled;
    public Task Ready => ready.Task;
    public void Enable() => Interlocked.Exchange(ref enabled, 1);
    public void Release() => resume.TrySetResult();

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("FROM inventory.stocks", StringComparison.Ordinal) &&
            Interlocked.Exchange(ref enabled, 0) == 1)
        {
            ready.TrySetResult();
            await resume.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
        }

        return result;
    }
}

internal sealed class FailOrderUpdate : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is OrdersDbContext orders &&
            orders.ChangeTracker.Entries<Order>().Any(entry => entry.State == EntityState.Modified))
            throw new DbUpdateException("Order update failed during the integration test.");

        return ValueTask.FromResult(result);
    }
}
