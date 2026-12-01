using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Orders.Application.Security;

public sealed class OrderAccessPolicy(Guid? customerId, bool isAdmin)
{
    public static Error Forbidden { get; } = new(
        "order.forbidden", "Você não tem acesso aos pedidos desse cliente.", ErrorType.Forbidden);

    public bool CanAccess(Guid orderCustomerId) => isAdmin || customerId == orderCustomerId;

    public Result<Guid?> GetCustomerFilter(Guid? requestedCustomer)
    {
        if (isAdmin)
            return Result<Guid?>.Success(requestedCustomer);

        if (customerId is { } ownCustomer &&
            (requestedCustomer is null || requestedCustomer == ownCustomer))
            return Result<Guid?>.Success(ownCustomer);

        return Result<Guid?>.Failure(Forbidden);
    }
}
