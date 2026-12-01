namespace Nstech.Modules.Inventory.Domain;

internal sealed class Stock
{
    public Guid ProductId { get; init; }
    public int AvailableQuantity { get; set; }
}
