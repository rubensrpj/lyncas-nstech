namespace Nstech.Modules.Catalog.Domain;

internal sealed class Product
{
    public Guid Id { get; init; }
    public required string Name { get; set; }
    public decimal UnitPrice { get; set; }
    public required string Currency { get; set; }
    public bool IsArchived { get; set; }
}
