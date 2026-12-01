using Microsoft.EntityFrameworkCore;
using Npgsql;
using Nstech.Modules.Identity.Application;
using Nstech.Modules.Identity.Domain;
using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Identity.Infrastructure;

internal sealed class PostgresUserAccounts(IdentityDbContext db, IUserAccountTransaction transaction) : IUserAccounts
{
    private static readonly Error NotFound = new("user.not_found", "Usuário não encontrado.", ErrorType.NotFound);
    private static readonly Error Duplicate = new("user.username_taken", "Nome de usuário em uso.", ErrorType.Conflict);
    private static readonly Error LastAdmin = new("user.last_admin", "Mantenha pelo menos um administrador.", ErrorType.Conflict);
    private static readonly Error ConcurrentChange = new("user.conflict", "As contas foram alteradas. Consulte novamente.", ErrorType.Conflict);

    private static IQueryable<UserResponse> Project(IQueryable<UserAccount> users) =>
        users.Select(user => new UserResponse(user.Id, user.Username, user.Role.ToString(), user.CustomerId));

    public Task<UserResponse[]> ListAsync(int offset, int limit, CancellationToken ct) =>
        Project(db.Users.AsNoTracking().OrderBy(user => user.NormalizedUsername).Skip(offset).Take(limit)).ToArrayAsync(ct);

    public async Task<Result<UserResponse>> GetAsync(Guid id, CancellationToken ct)
    {
        var user = await Project(db.Users.AsNoTracking().Where(user => user.Id == id)).SingleOrDefaultAsync(ct);
        return user is null ? Result<UserResponse>.Failure(NotFound) : Result<UserResponse>.Success(user);
    }

    public Task<Result<UserResponse>> CreateAsync(UserChanges changes, CancellationToken ct)
    {
        var (hash, salt) = Pbkdf2PasswordHasher.HashPassword(changes.Password!);
        var user = new UserAccount(Guid.NewGuid(), changes.Username, changes.Role, changes.ResolveCustomerId(null),
            hash, salt, Pbkdf2PasswordHasher.Iterations);
        db.Users.Add(user);
        return SaveUserAsync(user, false, changes.CustomerId is null ? user.CustomerId : null, ct);
    }

    public async Task<Result<UserResponse>> UpdateAsync(Guid id, UserChanges changes, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct);
        if (user is null)
            return Result<UserResponse>.Failure(NotFound);

        var removingAdmin = user.Role == UserRole.Admin && changes.Role != UserRole.Admin;
        var needsCustomer = changes.CustomerId is null && user.CustomerId is null;
        user.UpdateProfile(changes.Username, changes.Role, changes.ResolveCustomerId(user.CustomerId));
        if (changes.Password is { } password)
        {
            var (hash, salt) = Pbkdf2PasswordHasher.HashPassword(password);
            user.ChangePassword(hash, salt, Pbkdf2PasswordHasher.Iterations);
        }
        return await SaveUserAsync(user, removingAdmin, needsCustomer ? user.CustomerId : null, ct);
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken ct)
    {
        var user = await db.Users.FindAsync([id], ct);
        if (user is null)
            return Result<bool>.Failure(NotFound);

        db.Users.Remove(user);
        var error = await SaveAsync(user, user.Role == UserRole.Admin, null, ct);
        return error is null ? Result<bool>.Success(true) : Result<bool>.Failure(error);
    }

    private async Task<Result<UserResponse>> SaveUserAsync(UserAccount user, bool removingAdmin, Guid? newCustomerId, CancellationToken ct)
    {
        var error = await SaveAsync(user, removingAdmin, newCustomerId, ct);
        return error is null
            ? Result<UserResponse>.Success(new UserResponse(user.Id, user.Username, user.Role.ToString(), user.CustomerId))
            : Result<UserResponse>.Failure(error);
    }

    private async Task<Error?> SaveAsync(UserAccount user, bool removingAdmin, Guid? newCustomerId, CancellationToken ct)
    {
        try
        {
            if (removingAdmin || newCustomerId.HasValue)
                return await transaction.ExecuteAsync(newCustomerId, user.Username, removingAdmin, async token =>
                {
                    if (removingAdmin && !await db.Users.AnyAsync(other => other.Id != user.Id && other.Role == UserRole.Admin, token))
                        return LastAdmin;
                    await db.SaveChangesAsync(token);
                    return null;
                }, ct);

            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ix_users_normalized_username" })
        {
            return Duplicate;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "fk_users_customers_customer_id" })
        {
            return new Error("customer.not_found", "Cliente não encontrado.", ErrorType.BusinessRule);
        }
        catch (Exception ex) when (ex is DbUpdateConcurrencyException or ConcurrencyConflictException ||
            ex.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure })
        {
            return ConcurrentChange;
        }
    }

}
