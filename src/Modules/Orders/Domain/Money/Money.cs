namespace Nstech.Modules.Orders.Domain.Money;

public sealed record Money
{
    public const decimal MaximumAmount = 9_999_999_999_999_999.99m;

    private Money() { }

    public Money(decimal amount, Currency currency)
    {
        if (amount is < 0 or > MaximumAmount || decimal.Round(amount, 2) != amount)
            throw new ArgumentOutOfRangeException(nameof(amount), "Use a nonnegative amount with up to two decimal places.");

        if (currency == default)
            throw new ArgumentException("A supported currency is required.", nameof(currency));

        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; private init; }
    public Currency Currency { get; private init; }
}
