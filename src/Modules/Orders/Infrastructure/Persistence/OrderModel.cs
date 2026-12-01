using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Orders.Domain.Money;
using Nstech.Modules.Orders.Domain.Orders;

namespace Nstech.Modules.Orders.Infrastructure.Persistence;

internal static class OrderModel
{
    internal static void Configure(ModelBuilder model)
    {
        model.Entity<Order>(order =>
        {
            order.ToTable("orders", table => table.HasCheckConstraint("ck_orders_total", "total_amount >= 0"));
            order.HasKey(value => value.Id);
            order.Property(value => value.Id).ValueGeneratedNever();
            order.Property(value => value.Currency).HasColumnType("character(3)")
                .HasConversion(value => value.Code, value => Currency.Parse(value));
            order.Property(value => value.Status).HasConversion<string>().HasMaxLength(16);
            order.Property(value => value.Total).HasColumnName("total_amount").HasPrecision(18, 2);
            order.Property(value => value.CreatedAt).HasColumnType("timestamp with time zone");
            order.Property<uint>("xmin").IsRowVersion();
            order.HasMany(value => value.Items).WithOne().HasForeignKey("OrderId").IsRequired();
            order.Navigation(value => value.Items).HasField("_items").UsePropertyAccessMode(PropertyAccessMode.Field);
            order.HasIndex(value => new { value.CustomerId, value.CreatedAt, value.Id }).IsDescending(false, true, true);
            order.HasIndex(value => new { value.Status, value.CreatedAt, value.Id }).IsDescending(false, true, true);
            order.HasIndex(value => new { value.CreatedAt, value.Id }).IsDescending(true, true);
        });

        model.Entity<OrderItem>(item =>
        {
            item.ToTable("order_items", table =>
            {
                table.HasCheckConstraint("ck_order_items_quantity", "quantity > 0");
                table.HasCheckConstraint("ck_order_items_unit_price", "unit_price_amount >= 0");
            });
            item.HasKey(value => value.Id);
            item.Property(value => value.Id).ValueGeneratedNever();
            item.Property(value => value.UnitPrice).HasColumnName("unit_price_amount").HasPrecision(18, 2);
            item.HasIndex("OrderId", nameof(OrderItem.ProductId)).IsUnique();
        });
    }
}
