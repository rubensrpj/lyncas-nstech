using Microsoft.Extensions.Time.Testing;
using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Catalog.Application;
using Nstech.Modules.Inventory.Application;
using Nstech.Shared.Core.Results;
using Nstech.Modules.Orders.Application.Orders;
using Nstech.Modules.Orders.Application.Security;
using Nstech.Modules.Orders.Domain.Money;
using Nstech.Modules.Orders.Domain.Orders;
using Shouldly;

namespace Nstech.Modules.Orders.Application.Tests;

public sealed class OrderUseCaseTests
{
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid ProductId = Guid.NewGuid();
    private static readonly Currency Real = Currency.Parse("BRL");
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreationValidatesAvailabilityWithoutReservingStock()
    {
        var store = new Store();
        var handler = new CreateOrderHandler(store, store, store,
            new OrderAccessPolicy(CustomerId, isAdmin: false), new FakeTimeProvider(Now), new CreateOrderValidator());

        var result = await handler.HandleAsync(new CreateOrderRequest(CustomerId, "BRL", [new(ProductId, 3)]), TestContext.Current.CancellationToken);

        result.Value.Total.ShouldBe(30m);
        result.Value.CreatedAt.ShouldBe(Now);
        store.AvailableQuantity.ShouldBe(5);
        store.Saves.ShouldBe(1);
    }

    [Fact]
    public async Task InsufficientStockLeavesCreationUncommitted()
    {
        var store = new Store();
        var handler = new CreateOrderHandler(store, store, store,
            new OrderAccessPolicy(CustomerId, isAdmin: false), new FakeTimeProvider(Now), new CreateOrderValidator());

        var result = await handler.HandleAsync(new CreateOrderRequest(CustomerId, "BRL", [new(ProductId, 6)]), TestContext.Current.CancellationToken);

        result.Error!.Code.ShouldBe("stock.insufficient");
        store.Saves.ShouldBe(0);
    }

    [Fact]
    public async Task ConfirmAndCancelAreIdempotent()
    {
        var store = new Store { Order = NewOrder() };
        var handler = new OrderStatusHandler(store, store, store, new OrderAccessPolicy(CustomerId, isAdmin: false));
        var ct = TestContext.Current.CancellationToken;

        (await handler.ConfirmAsync(store.Order.Id, ct)).IsSuccess.ShouldBeTrue();
        (await handler.ConfirmAsync(store.Order.Id, ct)).IsSuccess.ShouldBeTrue();
        store.AvailableQuantity.ShouldBe(2);
        store.Saves.ShouldBe(1);

        (await handler.CancelAsync(store.Order.Id, ct)).IsSuccess.ShouldBeTrue();
        (await handler.CancelAsync(store.Order.Id, ct)).IsSuccess.ShouldBeTrue();
        store.AvailableQuantity.ShouldBe(5);
        store.Saves.ShouldBe(2);
    }

    [Fact]
    public async Task CancelPlacedOrderPreservesStock()
    {
        var store = new Store { Order = NewOrder() };
        var handler = new OrderStatusHandler(store, store, store, new OrderAccessPolicy(CustomerId, isAdmin: false));

        (await handler.CancelAsync(store.Order.Id, TestContext.Current.CancellationToken))
            .Value.Status.ShouldBe(OrderStatus.Canceled);
        store.AvailableQuantity.ShouldBe(5);
        store.SharedTransactions.ShouldBe(0);
    }

    [Fact]
    public void ValidatorsCoverMissingItemsAndReversedDates()
    {
        var noItems = new CreateOrderValidator().Validate(new CreateOrderRequest(CustomerId, "BRL", null));
        noItems.IsValid.ShouldBeFalse();
        noItems.Errors.Select(error => error.PropertyName).ShouldContain("items");

        var reversedDates = new ListOrdersValidator().Validate(new ListOrdersQuery(null, null, Now, Now.AddDays(-1), 1, 20));
        reversedDates.IsValid.ShouldBeFalse();
        reversedDates.Errors.Select(error => error.PropertyName).ShouldContain("from");
    }

    private static Order NewOrder() => OrderRules.Place(CustomerId, Real,
        [new(ProductId, new Money(10m, Real), 3)], Now).Value;

    private sealed class Store : IOrderRepository, IProductCatalog, IInventory, IOrderTransitionTransaction
    {
        public Order? Order { get; set; }
        public int AvailableQuantity { get; private set; } = 5;
        public int Saves { get; private set; }
        public int SharedTransactions { get; private set; }

        public Task<Order?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
            ReadCurrentAsync(id, cancellationToken);

        public Task<Order?> ReadCurrentAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Order?.Id == id ? Order : null);

        public Task<IReadOnlyDictionary<Guid, ProductPrice>> ReadPricesAsync(Guid[] ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<Guid, ProductPrice>>(new Dictionary<Guid, ProductPrice> { [ProductId] = new(10m, Real.Code) });

        public Task<StockAvailability> ReadAvailabilityAsync(Guid[] ids, CancellationToken cancellationToken) =>
            Task.FromResult(new StockAvailability(new Dictionary<Guid, int> { [ProductId] = AvailableQuantity }));

        public Task<Error?> ReserveAsync(IReadOnlyList<StockMovement> items, CancellationToken cancellationToken)
        {
            AvailableQuantity -= items.Single().Quantity;
            return Task.FromResult<Error?>(null);
        }

        public Task<Error?> ReleaseAsync(IReadOnlyList<StockMovement> items, CancellationToken cancellationToken)
        {
            AvailableQuantity += items.Single().Quantity;
            return Task.FromResult<Error?>(null);
        }

        public async Task<Error?> AddAsync(Order order, CancellationToken cancellationToken)
        {
            Order = order;
            await SaveChangesAsync(cancellationToken);
            return null;
        }

        public Task<Error?> ExecuteAsync(
            Func<CancellationToken, Task<Error?>> operation, CancellationToken cancellationToken)
        {
            SharedTransactions++;
            return operation(cancellationToken);
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            Saves++;
            return Task.CompletedTask;
        }
    }
}
