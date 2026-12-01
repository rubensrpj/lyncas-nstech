using Nstech.Modules.Identity.Domain;
using Nstech.Shared.Application;
using Nstech.Shared.Core.Results;
using Nstech.Shared.Core.Security;

namespace Nstech.Modules.Identity.Application;

public sealed record UserResponse(Guid Id, string Username, string Role, Guid? CustomerId);

public sealed record CreateUserRequest(string Username, string Role, string Password, Guid? CustomerId = null);
public sealed record UpdateUserRequest(string Username, string Role, string? Password = null, Guid? CustomerId = null);

internal sealed record UserChanges(string Username, UserRole Role, Guid? CustomerId, string? Password)
{
    internal static Result<UserChanges> From(CreateUserRequest request) =>
        Validate(request.Username, request.Role, request.CustomerId, request.Password, creating: true);

    internal static Result<UserChanges> From(UpdateUserRequest request) =>
        Validate(request.Username, request.Role, request.CustomerId, request.Password, creating: false);

    private static Result<UserChanges> Validate(string username, string roleName, Guid? customerId, string? password, bool creating)
    {
        var errors = new Dictionary<string, string[]>();
        var name = username?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 128 || name.Any(char.IsControl))
            errors["username"] = ["Informe um usuário com até 128 caracteres, sem caracteres de controle."];
        if (roleName is not (AuthRoles.Admin or AuthRoles.Customer))
            errors["role"] = ["Informe Admin ou Customer."];
        if (customerId == Guid.Empty || (roleName == AuthRoles.Admin && customerId.HasValue))
            errors["customerId"] = ["Use um identificador válido para Customer e omita o campo para Admin."];
        if ((creating || password is not null) &&
            (string.IsNullOrWhiteSpace(password) || password.Length is < 15 or > 1024))
            errors["password"] = ["Informe uma senha entre 15 e 1024 caracteres."];

        if (errors.Count > 0)
            return Result<UserChanges>.Failure(new ValidationError(errors));

        var role = roleName == AuthRoles.Admin ? UserRole.Admin : UserRole.Customer;
        return Result<UserChanges>.Success(new UserChanges(name!, role, customerId, password));
    }

    internal Guid? ResolveCustomerId(Guid? current) =>
        Role == UserRole.Customer ? CustomerId ?? current ?? Guid.NewGuid() : null;
}

internal interface IUserAccounts
{
    Task<UserResponse[]> ListAsync(int offset, int limit, CancellationToken ct);
    Task<Result<UserResponse>> GetAsync(Guid id, CancellationToken ct);
    Task<Result<UserResponse>> CreateAsync(UserChanges changes, CancellationToken ct);
    Task<Result<UserResponse>> UpdateAsync(Guid id, UserChanges changes, CancellationToken ct);
    Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct);
}
