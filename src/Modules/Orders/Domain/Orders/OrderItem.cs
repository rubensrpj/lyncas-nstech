using Price = Nstech.Modules.Orders.Domain.Money.Money;

namespace Nstech.Modules.Orders.Domain.Orders;

public sealed class OrderItem
{
    private OrderItem() { }

    internal OrderItem(Guid id, Guid productId, decimal unitPrice, int quantity)
    {
        Id = id;
        ProductId = productId;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
}

public sealed record OrderLine(Guid ProductId, Price Price, int Quantity);
