using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Customers.Domain;

namespace Nstech.Modules.Customers.Infrastructure;

public sealed class CustomersDbContext(DbContextOptions<CustomersDbContext> options) : DbContext(options)
{
    internal DbSet<Customer> Customers => Set<Customer>();
    protected override void OnModelCreating(ModelBuilder model) => ConfigureModel(model);

    internal static void ConfigureModel(ModelBuilder model)
    {
        var entity = model.Entity<Customer>();
        entity.ToTable("customers", "customers");
        entity.HasKey(customer => customer.Id);
        entity.Property(customer => customer.Id).ValueGeneratedNever();
        entity.Property(customer => customer.Name).HasMaxLength(200);
    }
}
