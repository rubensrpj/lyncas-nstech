using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Inventory.Domain;

public static class StockRules
{
    public static Error? CheckAvailability(Guid productId, int available, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        return quantity > available ? InventoryErrors.Insufficient(productId) : null;
    }

    public static Result<int> Reserve(Guid productId, int available, int quantity) =>
        CheckAvailability(productId, available, quantity) is { } error
            ? Result<int>.Failure(error)
            : Result<int>.Success(available - quantity);

    public static Result<int> Release(Guid productId, int available, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        return quantity > int.MaxValue - available
            ? Result<int>.Failure(InventoryErrors.Capacity(productId))
            : Result<int>.Success(available + quantity);
    }
}
