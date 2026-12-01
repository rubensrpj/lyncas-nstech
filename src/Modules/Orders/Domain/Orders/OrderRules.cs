using Nstech.Modules.Orders.Domain.Money;
using Nstech.Shared.Core.Results;
using Price = Nstech.Modules.Orders.Domain.Money.Money;

namespace Nstech.Modules.Orders.Domain.Orders;

public static class OrderRules
{
    public static Result<Order> Place(
        Guid customerId, Currency currency, IReadOnlyCollection<OrderLine> lines, DateTimeOffset createdAt)
    {
        if (customerId == Guid.Empty)
            return Result<Order>.Failure(OrderErrors.InvalidCustomer);

        if (lines.Count == 0)
            return Result<Order>.Failure(OrderErrors.Empty);

        if (currency == default)
            return Result<Order>.Failure(OrderErrors.InvalidCurrency);

        var products = new HashSet<Guid>();
        var items = new List<OrderItem>(lines.Count);
        var total = 0m;
        foreach (var line in lines)
        {
            if (line.ProductId == Guid.Empty || !products.Add(line.ProductId))
                return Result<Order>.Failure(OrderErrors.InvalidProduct);

            if (line.Price.Currency != currency)
                return Result<Order>.Failure(OrderErrors.CurrencyMismatch);

            if (line.Quantity <= 0)
                return Result<Order>.Failure(OrderErrors.InvalidQuantity);

            var subtotal = line.Price.Amount * line.Quantity;
            if (subtotal > Price.MaximumAmount - total)
                return Result<Order>.Failure(OrderErrors.TotalTooLarge);

            total += subtotal;
            items.Add(new OrderItem(Guid.CreateVersion7(createdAt), line.ProductId, line.Price.Amount, line.Quantity));
        }

        return Result<Order>.Success(new Order(Guid.CreateVersion7(createdAt), customerId, currency,
            OrderStatus.Placed, total, createdAt.ToUniversalTime(), items));
    }

    public static bool CanTransition(OrderStatus current, OrderStatus destination) => destination switch
    {
        OrderStatus.Confirmed => current == OrderStatus.Placed,
        OrderStatus.Canceled => current is OrderStatus.Placed or OrderStatus.Confirmed,
        _ => false
    };

    public static Result<OrderStatus> ChangeStatus(Order order, OrderStatus destination)
    {
        if (!CanTransition(order.Status, destination))
            return Result<OrderStatus>.Failure(OrderErrors.InvalidTransition);

        order.Status = destination;
        return Result<OrderStatus>.Success(destination);
    }
}

public static class OrderErrors
{
    public static Error NotFound { get; } = new("order.not_found", "Pedido inexistente.", ErrorType.NotFound);
    public static Error InvalidTransition { get; } = new("order.invalid_transition", "Transição de estado inválida.", ErrorType.Conflict);
    public static Error Empty { get; } = new("order.empty", "Informe ao menos um item.", ErrorType.Validation);
    public static Error InvalidCustomer { get; } = new("order.invalid_customer", "Cliente inválido.", ErrorType.Validation);
    public static Error InvalidProduct { get; } = new("order.invalid_product", "Produto inválido ou repetido.", ErrorType.Validation);
    public static Error InvalidQuantity { get; } = new("order.invalid_quantity", "A quantidade deve ser positiva.", ErrorType.Validation);
    public static Error InvalidCurrency { get; } = new("order.invalid_currency", "Moeda não suportada.", ErrorType.Validation);
    public static Error CurrencyMismatch { get; } = new("order.currency_mismatch", "A moeda do produto difere da moeda do pedido.", ErrorType.BusinessRule);
    public static Error TotalTooLarge { get; } = new("order.total_too_large", "O total do pedido excede o limite.", ErrorType.BusinessRule);
}
