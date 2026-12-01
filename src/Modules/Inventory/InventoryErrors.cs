using Nstech.Shared.Core.Results;

namespace Nstech.Modules.Inventory;

public static class InventoryErrors
{
    public static Error Insufficient(Guid id) => new(
        "stock.insufficient", $"Estoque insuficiente para o produto {id}.", ErrorType.BusinessRule);

    public static Error Capacity(Guid id) => new(
        "stock.capacity", $"O estoque do produto {id} excederia o limite.", ErrorType.Conflict);
}
