using Nstech.Modules.Orders.Domain.Money;
using Nstech.Modules.Orders.Domain.Orders;
using Shouldly;

namespace Nstech.Domain.Tests.Orders;

public sealed class OrderTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly Currency Real = Currency.Parse("BRL");

    [Fact]
    public void PlaceSnapshotsPricesAndCalculatesTotal()
    {
        var customer = Guid.NewGuid();
        var result = OrderRules.Place(customer, Real,
            [new(Guid.NewGuid(), new Money(10.25m, Real), 2), new(Guid.NewGuid(), new Money(5m, Real), 1)], Now);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Total.ShouldBe(25.50m);
        result.Value.Currency.ShouldBe(Real);
        result.Value.CustomerId.ShouldBe(customer);
        result.Value.CreatedAt.ShouldBe(Now);
        result.Value.Status.ShouldBe(OrderStatus.Placed);
        result.Value.Items[0].UnitPrice.ShouldBe(10.25m);
    }

    [Fact]
    public void PlaceRejectsEmptyOrderAndMixedCurrencies()
    {
        OrderRules.Place(Guid.NewGuid(), Real, [], Now).Error.ShouldBe(OrderErrors.Empty);
        OrderRules.Place(Guid.NewGuid(), Real, [new(Guid.NewGuid(), new Money(1m, Currency.Parse("USD")), 1)], Now)
            .Error.ShouldBe(OrderErrors.CurrencyMismatch);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void PlaceRejectsNonPositiveQuantity(int quantity) =>
        OrderRules.Place(Guid.NewGuid(), Real, [new(Guid.NewGuid(), new Money(1, Real), quantity)], Now)
            .Error.ShouldBe(OrderErrors.InvalidQuantity);

    [Fact]
    public void PlaceRejectsRepeatedProductsAndTotalsOutsideDatabasePrecision()
    {
        var id = Guid.NewGuid();
        var line = new OrderLine(id, new Money(Money.MaximumAmount, Real), 1);
        OrderRules.Place(Guid.NewGuid(), Real, [line, line], Now).Error.ShouldBe(OrderErrors.InvalidProduct);
        OrderRules.Place(Guid.NewGuid(), Real, [line with { Quantity = 2 }], Now).Error.ShouldBe(OrderErrors.TotalTooLarge);
    }

    [Fact]
    public void OrderEnforcesStateTransitions()
    {
        var order = OrderRules.Place(Guid.NewGuid(), Real,
            [new(Guid.NewGuid(), new Money(1, Real), 1)], Now).Value;

        OrderRules.ChangeStatus(order, OrderStatus.Confirmed).Value.ShouldBe(OrderStatus.Confirmed);
        OrderRules.ChangeStatus(order, OrderStatus.Confirmed).Error.ShouldBe(OrderErrors.InvalidTransition);
        OrderRules.ChangeStatus(order, OrderStatus.Canceled).Value.ShouldBe(OrderStatus.Canceled);
        OrderRules.ChangeStatus(order, OrderStatus.Confirmed).Error.ShouldBe(OrderErrors.InvalidTransition);
        OrderRules.ChangeStatus(order, OrderStatus.Canceled).Error.ShouldBe(OrderErrors.InvalidTransition);
    }
}
