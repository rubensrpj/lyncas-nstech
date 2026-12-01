using Nstech.Modules.Orders.Domain.Money;

namespace Nstech.Modules.Orders.Domain.Orders;

public sealed class Order
{
    private readonly List<OrderItem> _items = [];

    private Order() { }

    internal Order(Guid id, Guid customerId, Currency currency, OrderStatus status,
        decimal total, DateTimeOffset createdAt, IReadOnlyCollection<OrderItem> items)
    {
        Id = id;
        CustomerId = customerId;
        Currency = currency;
        Status = status;
        Total = total;
        CreatedAt = createdAt;
        _items.AddRange(items);
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Currency Currency { get; private set; }
    public OrderStatus Status { get; internal set; }
    public decimal Total { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();
}
