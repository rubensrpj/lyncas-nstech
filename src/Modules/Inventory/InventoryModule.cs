using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nstech.Modules.Inventory.Application;
using Nstech.Modules.Inventory.Infrastructure;
using Nstech.Shared.Infrastructure;

namespace Nstech.Modules.Inventory;

public static class InventoryModule
{
    public static void AddInventoryModule(this IServiceCollection services)
    {
        services.AddPostgresContextWithSharedConnection<InventoryDbContext>();
        services.AddScoped<IInventory, PostgresInventory>();
        services.AddScoped<IStockQueries, PostgresInventory>();
        services.AddScoped<IStockRegistration, PostgresInventory>();
    }

    public static void ConfigureInventoryModel(this ModelBuilder model) => InventoryDbContext.ConfigureModel(model);
}
