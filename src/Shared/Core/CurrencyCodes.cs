namespace Nstech.Shared.Core;

public static class CurrencyCodes
{
    public static IReadOnlyList<string> Supported { get; } = Array.AsReadOnly<string>(["BRL", "USD", "EUR"]);
    public static string? Normalize(string? value)
    {
        var code = value?.Trim().ToUpperInvariant();
        return code is not null && Supported.Contains(code) ? code : null;
    }
}
