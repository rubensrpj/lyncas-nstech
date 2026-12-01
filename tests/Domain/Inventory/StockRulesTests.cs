using Nstech.Modules.Inventory.Domain;
using Shouldly;

namespace Nstech.Domain.Tests.Inventory;

public sealed class StockRulesTests
{
    [Fact]
    public void StockCannotBecomeNegativeOrOverflow()
    {
        var productId = Guid.NewGuid();

        StockRules.Reserve(productId, 4, 5).Error!.Code.ShouldBe("stock.insufficient");
        StockRules.Reserve(productId, 4, 4).Value.ShouldBe(0);
        StockRules.Release(productId, 0, 4).Value.ShouldBe(4);
        StockRules.Release(productId, 4, int.MaxValue).Error!.Code.ShouldBe("stock.capacity");
    }
}
