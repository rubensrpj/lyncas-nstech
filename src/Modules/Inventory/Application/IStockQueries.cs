namespace Nstech.Modules.Inventory.Application;

public sealed record StockResponse(Guid ProductId, int AvailableQuantity);

internal interface IStockQueries
{
    Task<StockResponse[]> ListAsync(Guid? productId, CancellationToken cancellationToken);
}
