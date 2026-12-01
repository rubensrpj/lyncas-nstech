using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Customers.Application;

public sealed record CustomerRequest(string Name);
public sealed record CustomerResponse(Guid CustomerId, string Name);
public sealed record CustomerListItem(Guid CustomerId, string Name, string? Username);

public interface ICustomerDirectory
{
    Task<CustomerResponse[]> ListAsync(Guid? customerId, CancellationToken ct);
    Task<CustomerResponse?> GetAsync(Guid id, CancellationToken ct);
    Task<CustomerResponse> CreateAsync(Guid id, string name, CancellationToken ct);
    Task<CustomerResponse?> UpdateAsync(Guid id, string name, CancellationToken ct);
    Task<Error?> DeleteAsync(Guid id, CancellationToken ct);
}

internal static class CustomerErrors
{
    internal static readonly Error NotFound = new("customer.not_found", "Cliente não encontrado.", ErrorType.NotFound);
    internal static readonly Error InUse = new("customer.in_use", "O cliente possui contas ou pedidos vinculados.", ErrorType.Conflict);
}
