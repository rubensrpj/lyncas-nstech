using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Inventory.Application;
using Nstech.Modules.Inventory.Domain;
using Nstech.Shared.Core.Results;
using Nstech.Shared.Infrastructure;

namespace Nstech.Modules.Inventory.Infrastructure;

internal sealed class PostgresInventory(InventoryDbContext db) : IInventory, IStockQueries, IStockRegistration
{
    public async Task OpenAsync(Guid productId, int quantity, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);
        db.Add(new Stock { ProductId = productId, AvailableQuantity = quantity });
        await db.SaveChangesAsync(ct);
    }

    public Task<StockResponse[]> ListAsync(Guid? productId, CancellationToken cancellationToken)
    {
        var stocks = db.Set<Stock>().AsQueryable();
        if (productId is { } id)
            stocks = stocks.Where(stock => stock.ProductId == id);

        return ReadBalances(stocks.OrderBy(stock => stock.ProductId)).ToArrayAsync(cancellationToken);
    }

    public async Task<StockAvailability> ReadAvailabilityAsync(Guid[] productIds, CancellationToken cancellationToken)
    {
        var stocks = db.Set<Stock>().Where(stock => productIds.Contains(stock.ProductId));
        var quantities = await ReadBalances(stocks)
            .ToDictionaryAsync(stock => stock.ProductId, stock => stock.AvailableQuantity, cancellationToken);
        return new StockAvailability(quantities);
    }

    private static IQueryable<StockResponse> ReadBalances(IQueryable<Stock> stocks) =>
        stocks.AsNoTracking().Select(stock => new StockResponse(stock.ProductId, stock.AvailableQuantity));

    public Task<Error?> ReserveAsync(IReadOnlyList<StockMovement> items, CancellationToken cancellationToken) =>
        ApplyAsync(items, reserve: true, cancellationToken);

    public Task<Error?> ReleaseAsync(IReadOnlyList<StockMovement> items, CancellationToken cancellationToken) =>
        ApplyAsync(items, reserve: false, cancellationToken);

    private async Task<Error?> ApplyAsync(
        IReadOnlyList<StockMovement> items, bool reserve, CancellationToken cancellationToken)
    {
        var productIds = items.Select(item => item.ProductId).Distinct().ToArray();
        var stocks = await db.Set<Stock>().Where(stock => productIds.Contains(stock.ProductId))
            .ToDictionaryAsync(stock => stock.ProductId, cancellationToken);

        var quantities = new Dictionary<Guid, int>(stocks.Count);
        foreach (var item in items)
        {
            if (!stocks.TryGetValue(item.ProductId, out var stock))
                return InventoryErrors.Insufficient(item.ProductId);

            var available = quantities.GetValueOrDefault(item.ProductId, stock.AvailableQuantity);
            var result = reserve
                ? StockRules.Reserve(item.ProductId, available, item.Quantity)
                : StockRules.Release(item.ProductId, available, item.Quantity);

            if (!result.IsSuccess)
                return result.Error;

            quantities[item.ProductId] = result.Value;
        }

        foreach (var (productId, quantity) in quantities)
            stocks[productId].AvailableQuantity = quantity;

        await db.SaveChangesWithConcurrencyCheckAsync(cancellationToken);
        return null;
    }
}
