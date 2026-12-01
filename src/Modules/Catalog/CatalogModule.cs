using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nstech.Modules.Catalog.Application;
using Nstech.Modules.Catalog.Infrastructure;
using Nstech.Shared.Infrastructure;

namespace Nstech.Modules.Catalog;

public static class CatalogModule
{
    public static void AddCatalogModule(this IServiceCollection services)
    {
        services.AddPostgresContextWithSharedConnection<CatalogDbContext>();
        services.AddScoped<IProductCatalog, PostgresProductCatalog>();
        services.AddScoped<IProductStore, PostgresProductCatalog>();
    }

    public static void ConfigureCatalogModel(this ModelBuilder model) => CatalogDbContext.ConfigureModel(model);
}
