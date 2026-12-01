namespace Nstech.Modules.Customers.Domain;

internal sealed class Customer
{
    public Guid Id { get; init; }
    public required string Name { get; set; }
}
