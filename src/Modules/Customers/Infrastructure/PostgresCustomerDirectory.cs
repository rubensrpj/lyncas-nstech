using Microsoft.EntityFrameworkCore;
using Npgsql;
using Nstech.Modules.Customers.Application;
using Nstech.Modules.Customers.Domain;
using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Customers.Infrastructure;

internal sealed class PostgresCustomerDirectory(CustomersDbContext db) : ICustomerDirectory
{
    public Task<CustomerResponse[]> ListAsync(Guid? customerId, CancellationToken ct)
    {
        var query = db.Customers.AsNoTracking();
        if (customerId.HasValue)
            query = query.Where(c => c.Id == customerId);
        return query.OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new CustomerResponse(c.Id, c.Name)).ToArrayAsync(ct);
    }

    public Task<CustomerResponse?> GetAsync(Guid id, CancellationToken ct) => db.Customers.AsNoTracking()
        .Where(c => c.Id == id).Select(c => new CustomerResponse(c.Id, c.Name)).SingleOrDefaultAsync(ct);

    public async Task<CustomerResponse> CreateAsync(Guid id, string name, CancellationToken ct)
    {
        db.Customers.Add(new Customer { Id = id, Name = name });
        await db.SaveChangesAsync(ct);
        return new CustomerResponse(id, name);
    }

    public async Task<CustomerResponse?> UpdateAsync(Guid id, string name, CancellationToken ct)
    {
        var count = await db.Customers.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Name, name), ct);
        return count == 0 ? null : new CustomerResponse(id, name);
    }

    public async Task<Error?> DeleteAsync(Guid id, CancellationToken ct)
    {
        try
        {
            return await db.Customers.Where(c => c.Id == id).ExecuteDeleteAsync(ct) == 0 ? CustomerErrors.NotFound : null;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return CustomerErrors.InUse;
        }
    }
}
