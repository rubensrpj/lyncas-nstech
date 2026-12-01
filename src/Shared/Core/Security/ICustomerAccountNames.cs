namespace Nstech.Shared.Core.Security;

public interface ICustomerAccountNames
{
    Task<Dictionary<Guid, string>> ReadAsync(Guid[] customerIds, CancellationToken ct);
}
