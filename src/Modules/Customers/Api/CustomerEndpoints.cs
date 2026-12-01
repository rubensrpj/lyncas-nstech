using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Nstech.Modules.Customers.Application;
using Nstech.Shared.Api;
using Nstech.Shared.Application;
using Nstech.Shared.Core.Security;

namespace Nstech.Modules.Customers.Api;

public static class CustomerEndpoints
{
    public static void MapCustomerEndpoints(this RouteGroupBuilder reads, RouteGroupBuilder adminWrites)
    {
        var customers = reads.MapGroup("/customers").WithTags("Customers");
        customers.MapGet("", ListAsync).WithSummary("Listar clientes para usar em pedidos")
            .WithDescription("Admin vê todos os cadastros comerciais. Customer vê o cadastro vinculado à sua conta. Use customerId em Orders.");
        customers.MapGet("/{id:guid}", GetAsync).WithSummary("Consultar cliente por ID").ProducesProblem(404);

        var writes = adminWrites.MapGroup("/customers").WithTags("Customers");
        writes.MapPost("", CreateAsync).WithSummary("Cadastrar cliente comercial").ProducesProblem(400)
            .WithDescription("Informe o nome do cliente. O cadastro pode existir sem login. Vincule uma conta pelo customerId em Users.");
        writes.MapPut("/{id:guid}", UpdateAsync).WithSummary("Alterar nome do cliente").ProducesProblem(400).ProducesProblem(404);
        writes.MapDelete("/{id:guid}", DeleteAsync).WithSummary("Excluir cliente sem contas ou pedidos").ProducesProblem(404).ProducesProblem(409);
    }

    private static async Task<Ok<CustomerListItem[]>> ListAsync(ClaimsPrincipal user, ICustomerDirectory directory,
        ICustomerAccountNames accounts, CancellationToken ct)
    {
        var admin = user.IsInRole(AuthRoles.Admin);
        var customers = await directory.ListAsync(admin ? null : OwnCustomerId(user), ct);
        var names = admin ? await accounts.ReadAsync(customers.Select(c => c.CustomerId).ToArray(), ct) : null;
        return TypedResults.Ok(customers.Select(c => new CustomerListItem(c.CustomerId, c.Name,
            admin ? names!.GetValueOrDefault(c.CustomerId) : user.FindFirstValue(AuthClaimTypes.Name))).ToArray());
    }

    private static Guid OwnCustomerId(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(AuthClaimTypes.CustomerId), out var id) ? id : Guid.Empty;

    private static async Task<Results<Ok<CustomerResponse>, ProblemHttpResult>> GetAsync(Guid id,
        ClaimsPrincipal user, ICustomerDirectory directory, CancellationToken ct)
    {
        if (!user.IsInRole(AuthRoles.Admin) && OwnCustomerId(user) != id)
            return CustomerErrors.NotFound.ToProblem();
        var customer = await directory.GetAsync(id, ct);
        return customer is null ? CustomerErrors.NotFound.ToProblem() : TypedResults.Ok(customer);
    }

    private static async Task<Results<Created<CustomerResponse>, ProblemHttpResult>> CreateAsync(CustomerRequest body,
        ICustomerDirectory directory, HttpRequest request, CancellationToken ct)
    {
        if (!RecordName.IsValid(body.Name))
            return RecordName.Invalid().ToProblem();
        var customer = await directory.CreateAsync(Guid.NewGuid(), body.Name.Trim(), ct);
        return TypedResults.Created($"{request.PathBase}{request.Path.Value?.TrimEnd('/')}/{customer.CustomerId}", customer);
    }

    private static async Task<Results<Ok<CustomerResponse>, ProblemHttpResult>> UpdateAsync(Guid id,
        CustomerRequest body, ICustomerDirectory directory, CancellationToken ct)
    {
        if (!RecordName.IsValid(body.Name))
            return RecordName.Invalid().ToProblem();
        var customer = await directory.UpdateAsync(id, body.Name.Trim(), ct);
        return customer is null ? CustomerErrors.NotFound.ToProblem() : TypedResults.Ok(customer);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(Guid id, ICustomerDirectory directory, CancellationToken ct)
    {
        var error = await directory.DeleteAsync(id, ct);
        return error is null ? TypedResults.NoContent() : error.ToProblem();
    }
}
