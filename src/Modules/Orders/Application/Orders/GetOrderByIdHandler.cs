using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Orders.Application.Security;
using Nstech.Shared.Core.Results;
using Nstech.Modules.Orders.Domain.Orders;

namespace Nstech.Modules.Orders.Application.Orders;

public sealed class GetOrderByIdHandler(IOrderQueries orders, OrderAccessPolicy access)
{
    public async Task<Result<OrderResponse>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var filter = access.GetCustomerFilter(null);
        if (!filter.IsSuccess)
            return Result<OrderResponse>.Failure(OrderErrors.NotFound);

        var order = await orders.FindAsync(id, filter.Value, cancellationToken);
        return order is null ? Result<OrderResponse>.Failure(OrderErrors.NotFound) : Result<OrderResponse>.Success(order);
    }
}
