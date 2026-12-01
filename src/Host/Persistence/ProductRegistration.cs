using Nstech.Modules.Catalog.Application;
using Nstech.Modules.Catalog.Infrastructure;
using Nstech.Modules.Inventory.Application;
using Nstech.Modules.Inventory.Infrastructure;
using Nstech.Shared.Infrastructure;

namespace Nstech.Host.Persistence;

internal sealed class ProductRegistration(CatalogDbContext catalog, InventoryDbContext inventory,
    IProductStore products, IStockRegistration stock) : IProductRegistration
{
    public async Task CreateAsync(ProductResponse product, int initialQuantity, CancellationToken ct)
    {
        var transaction = new PostgresTransaction(catalog, inventory);
        await transaction.ExecuteAsync(async token =>
        {
            await products.AddAsync(product, token);
            await stock.OpenAsync(product.ProductId, initialQuantity, token);
            return null;
        }, ct);
    }
}
