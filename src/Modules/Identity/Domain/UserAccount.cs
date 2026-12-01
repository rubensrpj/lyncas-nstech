namespace Nstech.Modules.Identity.Domain;

internal enum UserRole
{
    Admin,
    Customer
}

internal sealed class UserAccount
{
    private UserAccount() { }

    internal UserAccount(Guid id, string username, UserRole role, Guid? customerId,
        byte[] passwordHash, byte[] passwordSalt, int passwordIterations)
    {
        Id = id;
        Username = username;
        NormalizedUsername = Normalize(username);
        Role = role;
        CustomerId = customerId;
        PasswordHash = passwordHash;
        PasswordSalt = passwordSalt;
        PasswordIterations = passwordIterations;
    }

    public Guid Id { get; private set; }
    public string Username { get; private set; } = null!;
    public string NormalizedUsername { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public Guid? CustomerId { get; private set; }
    public byte[] PasswordHash { get; private set; } = null!;
    public byte[] PasswordSalt { get; private set; } = null!;
    public int PasswordIterations { get; private set; }
    public Guid SecurityStamp { get; private set; } = Guid.NewGuid();

    internal void UpdateProfile(string username, UserRole role, Guid? customerId)
    {
        if (Username == username && Role == role && CustomerId == customerId)
            return;

        Username = username;
        NormalizedUsername = Normalize(username);
        Role = role;
        CustomerId = customerId;
        SecurityStamp = Guid.NewGuid();
    }

    internal void ChangePassword(byte[] hash, byte[] salt, int iterations)
    {
        PasswordHash = hash;
        PasswordSalt = salt;
        PasswordIterations = iterations;
        SecurityStamp = Guid.NewGuid();
    }

    internal static string Normalize(string username) => username.Trim().ToUpperInvariant();
}
