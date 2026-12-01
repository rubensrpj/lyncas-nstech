using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Catalog;
using Nstech.Modules.Customers;
using Nstech.Modules.Inventory;
using Nstech.Modules.Orders;

namespace Nstech.Host.Persistence;

public sealed class CommerceMigrationsDbContext(DbContextOptions<CommerceMigrationsDbContext> options) : DbContext(options)
{
    internal const string HistorySchema = "ordering";

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema(HistorySchema);
        model.ConfigureCatalogModel();
        model.ConfigureCustomersModel();
        model.ConfigureInventoryModel();
        model.ConfigureOrdersModel();
    }
}
