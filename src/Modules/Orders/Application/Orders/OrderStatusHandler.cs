using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Inventory.Application;
using Nstech.Modules.Orders.Application.Security;
using Nstech.Modules.Orders.Domain.Orders;
using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Orders.Application.Orders;

public sealed class OrderStatusHandler(
    IOrderRepository orders,
    IOrderTransitionTransaction transaction,
    IInventory inventory,
    OrderAccessPolicy access)
{
    private const int MaxConcurrencyRetries = 1;

    public Task<Result<OrderResponse>> ConfirmAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id, OrderStatus.Confirmed, cancellationToken);

    public Task<Result<OrderResponse>> CancelAsync(Guid id, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id, OrderStatus.Canceled, cancellationToken);

    private async Task<Result<OrderResponse>> ChangeStatusAsync(
        Guid id, OrderStatus destination, CancellationToken cancellationToken)
    {
        var confirming = destination == OrderStatus.Confirmed;
        for (var attempt = 0; ; attempt++)
        {
            var order = await orders.FindForUpdateAsync(id, cancellationToken);
            if (order is null || !access.CanAccess(order.CustomerId))
                return Result<OrderResponse>.Failure(OrderErrors.NotFound);

            if (order.Status == destination)
                return ToSuccess(order);

            var movesStock = confirming || order.Status == OrderStatus.Confirmed;
            var transition = OrderRules.ChangeStatus(order, destination);
            if (!transition.IsSuccess)
                return Result<OrderResponse>.Failure(transition.Error!);

            try
            {
                if (!movesStock)
                {
                    await orders.SaveChangesAsync(cancellationToken);
                    return ToSuccess(order);
                }

                var stockError = await transaction.ExecuteAsync(async token =>
                {
                    if (await UpdateStockAsync(order, confirming, token) is { } error)
                        return error;

                    await orders.SaveChangesAsync(token);
                    return null;
                }, cancellationToken);

                if (stockError is null)
                    return ToSuccess(order);

                if (await ReadOutcomeAsync(id, destination, cancellationToken) is { } persisted)
                    return persisted;

                return Result<OrderResponse>.Failure(stockError);
            }
            catch (ConcurrencyConflictException)
            {
                if (attempt < MaxConcurrencyRetries)
                    continue;

                if (await ReadOutcomeAsync(id, destination, cancellationToken) is { } persisted)
                    return persisted;

                throw;
            }
        }
    }

    private Task<Error?> UpdateStockAsync(Order order, bool confirming, CancellationToken cancellationToken)
    {
        var items = order.Items.Select(item => new StockMovement(item.ProductId, item.Quantity)).ToArray();
        return confirming ? inventory.ReserveAsync(items, cancellationToken)
            : inventory.ReleaseAsync(items, cancellationToken);
    }

    private async Task<Result<OrderResponse>?> ReadOutcomeAsync(
        Guid id, OrderStatus destination, CancellationToken cancellationToken)
    {
        var order = await orders.ReadCurrentAsync(id, cancellationToken);
        if (order is null || !access.CanAccess(order.CustomerId))
            return Result<OrderResponse>.Failure(OrderErrors.NotFound);

        if (order.Status == destination)
            return ToSuccess(order);

        if (!OrderRules.CanTransition(order.Status, destination))
            return Result<OrderResponse>.Failure(OrderErrors.InvalidTransition);

        return null;
    }

    private static Result<OrderResponse> ToSuccess(Order order) => Result<OrderResponse>.Success(OrderResponse.FromOrder(order));
}
