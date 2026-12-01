using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Catalog.Application;
using Nstech.Modules.Catalog.Domain;

namespace Nstech.Modules.Catalog.Infrastructure;

internal sealed class PostgresProductCatalog(CatalogDbContext db) : IProductCatalog, IProductStore
{
    public Task<ProductResponse[]> ListAsync(CancellationToken cancellationToken) =>
        db.Set<Product>().AsNoTracking().OrderBy(product => product.Name).ThenBy(product => product.Id)
            .Select(product => new ProductResponse(product.Id, product.Name, product.UnitPrice, product.Currency))
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, ProductPrice>> ReadPricesAsync(
        Guid[] productIds, CancellationToken cancellationToken) =>
        await db.Set<Product>().AsNoTracking()
            .Where(product => productIds.Contains(product.Id))
            .Select(product => new { product.Id, product.UnitPrice, product.Currency })
            .ToDictionaryAsync(product => product.Id,
                product => new ProductPrice(product.UnitPrice, product.Currency), cancellationToken);

    public Task<ProductResponse?> GetAsync(Guid id, CancellationToken ct) =>
        db.Set<Product>().AsNoTracking().Where(p => p.Id == id)
            .Select(p => new ProductResponse(p.Id, p.Name, p.UnitPrice, p.Currency)).SingleOrDefaultAsync(ct);

    public async Task AddAsync(ProductResponse product, CancellationToken ct)
    {
        db.Add(new Product { Id = product.ProductId, Name = product.Name, UnitPrice = product.UnitPrice, Currency = product.Currency });
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> UpdateAsync(ProductResponse product, CancellationToken ct) =>
        await db.Set<Product>().Where(p => p.Id == product.ProductId).ExecuteUpdateAsync(set => set
            .SetProperty(p => p.Name, product.Name).SetProperty(p => p.UnitPrice, product.UnitPrice)
            .SetProperty(p => p.Currency, product.Currency), ct) == 1;

    public async Task<bool> ArchiveAsync(Guid id, CancellationToken ct) =>
        await db.Set<Product>().Where(p => p.Id == id).ExecuteUpdateAsync(set => set.SetProperty(p => p.IsArchived, true), ct) == 1;
}
