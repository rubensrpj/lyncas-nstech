using Nstech.Modules.Inventory.Domain;
using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Inventory.Application;

public readonly record struct StockMovement(Guid ProductId, int Quantity);

public sealed class StockAvailability(IReadOnlyDictionary<Guid, int> quantities)
{
    public Error? Check(Guid productId, int quantity) =>
        quantities.TryGetValue(productId, out var available)
            ? StockRules.CheckAvailability(productId, available, quantity)
            : InventoryErrors.Insufficient(productId);
}

public interface IInventory
{
    Task<StockAvailability> ReadAvailabilityAsync(Guid[] productIds, CancellationToken cancellationToken);
    Task<Error?> ReserveAsync(IReadOnlyList<StockMovement> items, CancellationToken cancellationToken);
    Task<Error?> ReleaseAsync(IReadOnlyList<StockMovement> items, CancellationToken cancellationToken);
}
