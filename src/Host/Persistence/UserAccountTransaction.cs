using System.Data;
using Nstech.Modules.Customers.Application;
using Nstech.Modules.Customers.Infrastructure;
using Nstech.Modules.Identity.Application;
using Nstech.Modules.Identity.Infrastructure;
using Nstech.Shared.Core.Results;
using Nstech.Shared.Infrastructure;

namespace Nstech.Host.Persistence;

internal sealed class UserAccountTransaction(IdentityDbContext identity, CustomersDbContext customers, ICustomerDirectory directory)
    : IUserAccountTransaction
{
    public Task<Error?> ExecuteAsync(Guid? newCustomerId, string username, bool removingAdmin,
        Func<CancellationToken, Task<Error?>> saveAccount, CancellationToken ct)
    {
        var transaction = newCustomerId.HasValue ? new PostgresTransaction(identity, customers) : new PostgresTransaction(identity);
        return transaction.ExecuteAsync(async token =>
        {
            if (newCustomerId is { } id)
                await directory.CreateAsync(id, username, token);
            return await saveAccount(token);
        }, ct, removingAdmin ? IsolationLevel.Serializable : IsolationLevel.ReadCommitted);
    }
}
