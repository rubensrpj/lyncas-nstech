using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Inventory.Domain;

namespace Nstech.Modules.Inventory.Infrastructure;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => ConfigureModel(modelBuilder);

    internal static void ConfigureModel(ModelBuilder model)
    {
        model.Entity<Stock>(stock =>
        {
            stock.ToTable("stocks", "inventory", table =>
                table.HasCheckConstraint("ck_stocks_available", "available_quantity >= 0"));
            stock.HasKey(value => value.ProductId);
            stock.Property(value => value.ProductId).ValueGeneratedNever();
            stock.Property<uint>("xmin").IsRowVersion();
        });
    }
}
