using Nstech.Modules.Inventory.Infrastructure;
using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Orders.Infrastructure.Persistence;
using Nstech.Shared.Core.Results;
using Nstech.Shared.Infrastructure;

namespace Nstech.Host.Persistence;

internal sealed class OrderTransitionTransaction(OrdersDbContext orders, InventoryDbContext inventory) : IOrderTransitionTransaction
{
    private readonly PostgresTransaction transaction = new(orders, inventory);

    public Task<Error?> ExecuteAsync(
        Func<CancellationToken, Task<Error?>> operation, CancellationToken cancellationToken) =>
        transaction.ExecuteAsync(operation, cancellationToken);
}
