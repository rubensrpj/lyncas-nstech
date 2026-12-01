using Nstech.Modules.Orders.Domain.Orders;

namespace Nstech.Modules.Orders.Application.Orders;

public sealed record OrderResponse(
    Guid Id, Guid CustomerId, OrderStatus Status, string Currency,
    decimal Total, DateTimeOffset CreatedAt, IReadOnlyList<OrderItemResponse> Items)
{
    internal static OrderResponse FromOrder(Order order) => new(
        order.Id, order.CustomerId, order.Status, order.Currency.Code, order.Total, order.CreatedAt,
        order.Items.OrderBy(item => item.ProductId)
            .Select(item => new OrderItemResponse(item.ProductId, item.UnitPrice, item.Quantity))
            .ToArray());
}

public sealed record OrderItemResponse(Guid ProductId, decimal UnitPrice, int Quantity)
{
    public decimal Subtotal => UnitPrice * Quantity;
}

public sealed record OrderSummaryResponse(
    Guid Id, Guid CustomerId, OrderStatus Status, string Currency, decimal Total, DateTimeOffset CreatedAt, int ItemCount);

public sealed record OrdersPageResponse(IReadOnlyList<OrderSummaryResponse> Items, int Page, int PageSize, int TotalCount, int TotalPages);
