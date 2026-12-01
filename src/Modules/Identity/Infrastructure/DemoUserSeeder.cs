using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Identity.Domain;

namespace Nstech.Modules.Identity.Infrastructure;

internal static class DemoUserSeeder
{
    private sealed record Account(Guid Id, string Username, UserRole Role, Guid? CustomerId, string Salt, string Hash);

    // Public demo accounts. These salts and hashes are used only by the Development seed.
    private static readonly Account[] Accounts =
    [
        new(Guid.Parse("b510f858-7fae-4d75-8e79-2fc8b3a44d01"), "admin", UserRole.Admin, null,
            "JJ1faVNWJl687IzwIOF6AA==", "BkAb8N/nqDKK/HAxpZWDXl61XICekzpRNhoiNvAYfsI="),
        new(Guid.Parse("b510f858-7fae-4d75-8e79-2fc8b3a44d02"), "cliente.a", UserRole.Customer,
            Guid.Parse("c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6a1"), "+ivweMbqovYKf0qXJjukGQ==", "i6bvkBHsOvdD7fvG52FEWSHo6g7op2H5J0H4J1knOjw="),
        new(Guid.Parse("b510f858-7fae-4d75-8e79-2fc8b3a44d03"), "cliente.b", UserRole.Customer,
            Guid.Parse("c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6b2"), "TQJxyLCqHiL8LQgqec+X0g==", "FV8raSCQPLUVmmHILTyn2W+WssLO38/ABRlIdZRd4fI=")
    ];

    internal static async Task SeedAsync(IdentityDbContext db, CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(cancellationToken))
            return;

        AddAccounts(db);
        await db.SaveChangesAsync(cancellationToken);
    }

    internal static void Seed(IdentityDbContext db)
    {
        if (db.Users.Any())
            return;

        AddAccounts(db);
        db.SaveChanges();
    }

    private static void AddAccounts(IdentityDbContext db)
    {
        db.Users.AddRange(Accounts.Select(account => new UserAccount(account.Id, account.Username, account.Role,
            account.CustomerId, Convert.FromBase64String(account.Hash), Convert.FromBase64String(account.Salt),
            Pbkdf2PasswordHasher.Iterations)));
    }
}
