using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Identity.Domain;

namespace Nstech.Modules.Identity.Infrastructure;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options) : DbContext(options)
{
    public const string Schema = "identity";
    internal DbSet<UserAccount> Users => Set<UserAccount>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema(Schema);
        model.Entity<UserAccount>(user =>
        {
            user.ToTable("users", table =>
            {
                table.HasCheckConstraint("ck_users_role_customer",
                    "(role = 'Admin' AND customer_id IS NULL) OR (role = 'Customer' AND customer_id IS NOT NULL)");
                table.HasCheckConstraint("ck_users_password_parameters",
                    "password_iterations >= 600000 AND octet_length(password_salt) >= 16 AND octet_length(password_hash) = 32");
            });
            user.HasKey(value => value.Id);
            user.Property(value => value.Id).ValueGeneratedNever();
            user.Property(value => value.Username).HasMaxLength(128);
            user.Property(value => value.SecurityStamp).HasDefaultValueSql("gen_random_uuid()").IsConcurrencyToken();
            user.Property(value => value.NormalizedUsername).HasMaxLength(128);
            user.Property(value => value.Role).HasConversion<string>().HasMaxLength(16);
            user.HasIndex(value => value.NormalizedUsername).IsUnique();
        });
    }
}
