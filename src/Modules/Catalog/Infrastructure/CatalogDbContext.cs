using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Catalog.Domain;

namespace Nstech.Modules.Catalog.Infrastructure;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => ConfigureModel(modelBuilder);

    internal static void ConfigureModel(ModelBuilder model)
    {
        model.Entity<Product>(product =>
        {
            product.ToTable("products", "catalog");
            product.HasKey(value => value.Id);
            product.HasQueryFilter(value => !value.IsArchived);
            product.Property(value => value.Id).ValueGeneratedNever();
            product.Property(value => value.Name).HasMaxLength(200);
            product.Property(value => value.UnitPrice).HasColumnName("price_amount").HasPrecision(18, 2);
            product.Property(value => value.Currency).HasColumnName("price_currency").HasColumnType("character(3)");
        });
    }
}
