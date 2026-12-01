namespace Nstech.Modules.Catalog.Application;

public sealed record ProductPrice(decimal Amount, string Currency);

public interface IProductCatalog
{
    Task<IReadOnlyDictionary<Guid, ProductPrice>> ReadPricesAsync(Guid[] productIds, CancellationToken cancellationToken);
}
