using FluentValidation;
using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Orders.Application.Security;
using Nstech.Modules.Catalog.Application;
using Nstech.Modules.Inventory.Application;
using MoneyValue = Nstech.Modules.Orders.Domain.Money.Money;
using Nstech.Modules.Orders.Domain.Money;
using Nstech.Modules.Orders.Domain.Orders;
using Nstech.Shared.Application;
using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Orders.Application.Orders;

public sealed record CreateOrderRequest(Guid CustomerId, string? Currency, IReadOnlyList<CreateOrderItemRequest?>? Items);
public sealed record CreateOrderItemRequest(Guid ProductId, int Quantity);

public sealed class CreateOrderValidator : AbstractValidator<CreateOrderRequest>
{
    public CreateOrderValidator()
    {
        RuleFor(command => command.CustomerId).NotEmpty().OverridePropertyName("customerId");
        RuleFor(command => command.Currency).Must(value => Currency.TryParse(value, out _))
            .WithMessage("Informe uma moeda suportada.").OverridePropertyName("currency");
        RuleFor(command => command.Items).Cascade(CascadeMode.Stop).NotEmpty()
            .Must(HasDistinctProducts)
            .WithMessage("Informe itens válidos e produtos distintos.").OverridePropertyName("items");

        RuleForEach(command => command.Items)
            .Where(item => item is not null)
            .ChildRules(item =>
            {
                item.RuleFor(line => line!.ProductId).NotEmpty().OverridePropertyName("productId");
                item.RuleFor(line => line!.Quantity).GreaterThan(0).OverridePropertyName("quantity");
            })
            .OverridePropertyName("items");
    }

    private static bool HasDistinctProducts(IReadOnlyList<CreateOrderItemRequest?>? items)
    {
        if (items is null)
            return false;

        var products = new HashSet<Guid>();
        return items.All(item => item is not null && products.Add(item.ProductId));
    }
}

public sealed class CreateOrderHandler(
    IProductCatalog products,
    IInventory inventory,
    IOrderRepository orders,
    OrderAccessPolicy access,
    TimeProvider clock,
    IValidator<CreateOrderRequest> validator)
{
    public async Task<Result<OrderResponse>> HandleAsync(CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return Result<OrderResponse>.Failure(ValidationError.From(validation));

        if (!access.CanAccess(request.CustomerId))
            return Result<OrderResponse>.Failure(OrderAccessPolicy.Forbidden);

        var items = request.Items!;
        var ids = items.Select(item => item!.ProductId).ToArray();
        var catalog = await products.ReadPricesAsync(ids, cancellationToken);
        var availability = await inventory.ReadAvailabilityAsync(ids, cancellationToken);

        var lines = new List<OrderLine>(items.Count);
        foreach (var item in items)
        {
            var id = item!.ProductId;
            if (!catalog.TryGetValue(id, out var product))
                return Result<OrderResponse>.Failure(new Error(
                    "product.not_found", $"Produto {id} inexistente.", ErrorType.BusinessRule));

            if (availability.Check(id, item.Quantity) is { } stockError)
                return Result<OrderResponse>.Failure(stockError);

            lines.Add(new OrderLine(id, new MoneyValue(product.Amount, Currency.Parse(product.Currency)), item.Quantity));
        }

        var placed = OrderRules.Place(request.CustomerId, Currency.Parse(request.Currency!), lines, clock.GetUtcNow());
        if (!placed.IsSuccess)
            return Result<OrderResponse>.Failure(placed.Error!);

        var error = await orders.AddAsync(placed.Value, cancellationToken);
        return error is null ? Result<OrderResponse>.Success(OrderResponse.FromOrder(placed.Value))
            : Result<OrderResponse>.Failure(error);
    }
}
