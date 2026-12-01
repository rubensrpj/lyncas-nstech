using Microsoft.EntityFrameworkCore;
using Nstech.Shared.Core.Security;
using Nstech.Modules.Identity.Domain;

namespace Nstech.Modules.Identity.Infrastructure;

internal sealed class CustomerQueries(IdentityDbContext db) : ICustomerAccountNames
{
    public Task<Dictionary<Guid, string>> ReadAsync(Guid[] customerIds, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => u.Role == UserRole.Customer && customerIds.Contains(u.CustomerId!.Value))
            .GroupBy(u => u.CustomerId!.Value)
            .Select(group => new { Id = group.Key, Username = group.Min(u => u.Username)! })
            .ToDictionaryAsync(row => row.Id, row => row.Username, ct);
}
