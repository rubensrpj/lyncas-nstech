using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Identity.Application;

public interface IUserAccountTransaction
{
    Task<Error?> ExecuteAsync(Guid? newCustomerId, string username, bool removingAdmin,
        Func<CancellationToken, Task<Error?>> saveAccount, CancellationToken ct);
}
