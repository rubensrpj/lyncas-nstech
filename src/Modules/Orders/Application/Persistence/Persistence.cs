using Nstech.Modules.Orders.Application.Orders;
using Nstech.Modules.Orders.Domain.Orders;
using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Orders.Application.Persistence;

public interface IOrderRepository
{
    Task<Order?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken);
    Task<Order?> ReadCurrentAsync(Guid id, CancellationToken cancellationToken);
    Task<Error?> AddAsync(Order order, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IOrderTransitionTransaction
{
    Task<Error?> ExecuteAsync(Func<CancellationToken, Task<Error?>> operation, CancellationToken cancellationToken);
}

public interface IOrderQueries
{
    Task<OrderResponse?> FindAsync(Guid id, Guid? customerFilter, CancellationToken cancellationToken);
    Task<OrdersPageResponse> ListAsync(ListOrdersQuery query, Guid? customerFilter, CancellationToken cancellationToken);
}
