using Nstech.Shared.Core;

namespace Nstech.Modules.Orders.Domain.Money;

public readonly record struct Currency
{
    private Currency(string code) => Code = code;

    public string Code { get; }
    public static IReadOnlyList<string> SupportedCodes => CurrencyCodes.Supported;

    public static bool TryParse(string? input, out Currency currency)
    {
        if (CurrencyCodes.Normalize(input) is { } code)
        {
            currency = new Currency(code);
            return true;
        }

        currency = default;
        return false;
    }

    public static Currency Parse(string input) =>
        TryParse(input, out var currency) ? currency : throw new ArgumentException("Unsupported currency.", nameof(input));
}
