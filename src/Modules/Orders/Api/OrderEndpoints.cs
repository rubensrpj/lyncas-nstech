using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;
using Nstech.Modules.Orders.Application.Orders;
using Nstech.Modules.Orders.Domain.Money;
using Nstech.Modules.Orders.Domain.Orders;
using Nstech.Shared.Api;
using Nstech.Shared.Application;
using Nstech.Shared.Core.Security;

namespace Nstech.Modules.Orders.Api;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this RouteGroupBuilder api)
    {
        var orders = api.MapGroup("/orders").WithTags("Orders")
            .RequireAuthorization(policy => policy.RequireRole(AuthRoles.Customer, AuthRoles.Admin));
        var writes = orders.MapGroup("").RequireRateLimiting(ApiRateLimits.Write);
        var reads = orders.MapGroup("").RequireRateLimiting(ApiRateLimits.Read);

        writes.MapPost("", CreateAsync).ProducesProblem(400).ProducesProblem(422)
            .WithDescription("Consulte GET /customers para obter o customerId e GET /products para obter productId e currency. GET /stock informa o saldo disponível. Todos os itens devem ter a mesma moeda. GET /currencies lista os códigos aceitos.");
        writes.MapPost("/{id:guid}/confirm", ConfirmAsync)
            .RequireAuthorization(policy => policy.RequireRole(AuthRoles.Admin))
            .ProducesProblem(404).ProducesProblem(409).ProducesProblem(422);
        writes.MapPost("/{id:guid}/cancel", CancelAsync).ProducesProblem(404).ProducesProblem(409);
        reads.MapGet("/{id:guid}", GetAsync).ProducesProblem(404);
        reads.MapGet("", ListAsync).ProducesProblem(400);
    }

    public static void MapCurrencyEndpoints(this RouteGroupBuilder api) =>
        api.MapGet("/currencies", () => Currency.SupportedCodes)
            .WithTags("Currencies").WithSummary("Consultar as moedas aceitas em pedidos")
            .WithDescription("Use o código da moeda informada em cada produto do pedido.");

    private static async Task<Results<Created<OrderResponse>, ProblemHttpResult>> CreateAsync(
        CreateOrderRequest body, CreateOrderHandler createOrder,
        HttpContext context, CancellationToken cancellationToken)
    {
        var result = await createOrder.HandleAsync(body, cancellationToken);
        if (result.Error is { } error)
            return error.ToProblem();

        var order = result.Value;
        var resource = $"{context.Request.PathBase}{context.Request.Path.Value?.TrimEnd('/')}/{order.Id}";
        return TypedResults.Created(resource, order);
    }

    private static async Task<Results<Ok<OrderResponse>, ProblemHttpResult>> ConfirmAsync(
        Guid id, OrderStatusHandler orders, CancellationToken cancellationToken) =>
        (await orders.ConfirmAsync(id, cancellationToken)).ToOk();

    private static async Task<Results<Ok<OrderResponse>, ProblemHttpResult>> CancelAsync(
        Guid id, OrderStatusHandler orders, CancellationToken cancellationToken) =>
        (await orders.CancelAsync(id, cancellationToken)).ToOk();

    private static async Task<Results<Ok<OrderResponse>, ProblemHttpResult>> GetAsync(
        Guid id, GetOrderByIdHandler getOrder, CancellationToken cancellationToken) =>
        (await getOrder.HandleAsync(id, cancellationToken)).ToOk();

    private static async Task<Results<Ok<OrdersPageResponse>, ProblemHttpResult>> ListAsync(
        [AsParameters] ListOrdersRequest query,
        ListOrdersHandler listOrders,
        CancellationToken cancellationToken)
    {
        OrderStatus? status = null;
        if (query.Status is { } filter)
        {
            if (!Enum.TryParse<OrderStatus>(filter, ignoreCase: true, out var parsed) ||
                !string.Equals(Enum.GetName(parsed), filter, StringComparison.OrdinalIgnoreCase))
                return new ValidationError(new Dictionary<string, string[]> { ["status"] = ["Status inválido."] }).ToProblem();

            status = parsed;
        }

        var request = new ListOrdersQuery(query.CustomerId, status, query.From, query.To, query.Page ?? 1, query.PageSize ?? 20);
        var result = await listOrders.HandleAsync(request, cancellationToken);
        return result.ToOk();
    }
}
