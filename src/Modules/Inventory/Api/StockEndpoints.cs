using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nstech.Modules.Inventory.Application;

namespace Nstech.Modules.Inventory.Api;

public static class StockEndpoints
{
    public static void MapStockEndpoints(this RouteGroupBuilder api) =>
        api.MapGet("/stock", (Guid? productId, IStockQueries stock, CancellationToken cancellationToken) =>
                stock.ListAsync(productId, cancellationToken))
            .WithTags("Inventory").WithSummary("Consultar o estoque disponível")
            .WithDescription("Retorna o saldo atual por produto. Para consultar um produto específico, informe o productId obtido em GET /products.");
}
