using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Nstech.Modules.Catalog.Application;
using Nstech.Shared.Api;

namespace Nstech.Modules.Catalog.Api;

public static class ProductEndpoints
{
    public static void MapProductEndpoints(this RouteGroupBuilder reads, RouteGroupBuilder adminWrites)
    {
        var products = reads.MapGroup("/products").WithTags("Products");
        products.MapGet("", (IProductStore store, CancellationToken ct) => store.ListAsync(ct))
            .WithSummary("Listar produtos ativos, preços e moedas");
        products.MapGet("/{id:guid}", GetAsync).WithSummary("Consultar um produto").ProducesProblem(404);

        var writes = adminWrites.MapGroup("/products").WithTags("Products");
        writes.MapPost("", CreateAsync).WithSummary("Cadastrar produto e abrir seu estoque").ProducesProblem(400)
            .WithDescription("Informe name, unitPrice, currency e, opcionalmente, initialQuantity (padrão zero). Consulte o saldo em GET /stock.");
        writes.MapPut("/{id:guid}", UpdateAsync).WithSummary("Atualizar nome, preço e moeda").ProducesProblem(400).ProducesProblem(404);
        writes.MapDelete("/{id:guid}", DeleteAsync).WithSummary("Retirar produto do catálogo").ProducesProblem(404)
            .WithDescription("O produto deixa de aparecer no catálogo e de aceitar novos pedidos. Pedidos anteriores mantêm seus preços e podem ser confirmados ou cancelados.");
    }

    private static async Task<Results<Ok<ProductResponse>, ProblemHttpResult>> GetAsync(Guid id, IProductStore store, CancellationToken ct)
    {
        var product = await store.GetAsync(id, ct);
        return product is null ? ProductValidation.NotFound.ToProblem() : TypedResults.Ok(product);
    }

    private static async Task<Results<Created<ProductResponse>, ProblemHttpResult>> CreateAsync(CreateProductRequest body,
        IProductRegistration registration, HttpRequest request, CancellationToken ct)
    {
        var product = ProductValidation.Validate(Guid.NewGuid(), body.Name, body.UnitPrice, body.Currency, body.InitialQuantity);
        if (product.Error is { } error)
            return error.ToProblem();
        await registration.CreateAsync(product.Value, body.InitialQuantity, ct);
        return TypedResults.Created($"{request.PathBase}{request.Path.Value?.TrimEnd('/')}/{product.Value.ProductId}", product.Value);
    }

    private static async Task<Results<Ok<ProductResponse>, ProblemHttpResult>> UpdateAsync(Guid id, UpdateProductRequest body,
        IProductStore store, CancellationToken ct)
    {
        var product = ProductValidation.Validate(id, body.Name, body.UnitPrice, body.Currency);
        if (product.Error is { } error)
            return error.ToProblem();
        return await store.UpdateAsync(product.Value, ct) ? TypedResults.Ok(product.Value) : ProductValidation.NotFound.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(Guid id, IProductStore store, CancellationToken ct) =>
        await store.ArchiveAsync(id, ct) ? TypedResults.NoContent() : ProductValidation.NotFound.ToProblem();
}
