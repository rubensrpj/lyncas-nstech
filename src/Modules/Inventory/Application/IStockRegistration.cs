namespace Nstech.Modules.Inventory.Application;

public interface IStockRegistration
{
    Task OpenAsync(Guid productId, int quantity, CancellationToken ct);
}
