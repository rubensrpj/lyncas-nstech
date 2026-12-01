using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Identity.Application;
using Nstech.Modules.Identity.Domain;

namespace Nstech.Modules.Identity.Infrastructure;

internal sealed class PostgresUserCredentialStore(IdentityDbContext db) : IUserCredentialStore
{
    public async Task<UserIdentity?> AuthenticateAsync(string username, string password, CancellationToken cancellationToken)
    {
        var normalized = UserAccount.Normalize(username);
        var user = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(account => account.NormalizedUsername == normalized, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        var valid = Pbkdf2PasswordHasher.Verify(password, user);
        return valid && user is not null
            ? new UserIdentity(user.Id, user.Username, user.Role.ToString(), user.CustomerId, user.SecurityStamp)
            : null;
    }
}

internal static class Pbkdf2PasswordHasher
{
    internal const int Iterations = 600_000;
    private const int HashLength = 32;
    private static readonly byte[] DummySalt = RandomNumberGenerator.GetBytes(16);
    private static readonly byte[] DummyHash = RandomNumberGenerator.GetBytes(HashLength);

    internal static (byte[] Hash, byte[] Salt) HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashLength);
        return (hash, salt);
    }

    internal static bool Verify(string password, UserAccount? user)
    {
        Span<byte> actual = stackalloc byte[HashLength];
        // https://learn.microsoft.com/dotnet/api/system.security.cryptography.rfc2898derivebytes.pbkdf2
        Rfc2898DeriveBytes.Pbkdf2(password, user?.PasswordSalt ?? DummySalt, actual,
            user?.PasswordIterations ?? Iterations, HashAlgorithmName.SHA256);
        return CryptographicOperations.FixedTimeEquals(actual, user?.PasswordHash ?? DummyHash);
    }
}
