using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Nstech.Modules.Identity.Application;
using Nstech.Shared.Api;
using Nstech.Shared.Application;
using Nstech.Shared.Core.Security;

namespace Nstech.Modules.Identity.Api;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this RouteGroupBuilder api)
    {
        var users = api.MapGroup("/users").WithTags("Users")
            .RequireAuthorization(policy => policy.RequireRole(AuthRoles.Admin));
        var reads = users.MapGroup("").RequireRateLimiting(ApiRateLimits.Read);
        var writes = users.MapGroup("").RequireRateLimiting(ApiRateLimits.Write);

        reads.MapGet("", ListAsync).WithSummary("Listar usuários por página").ProducesProblem(400);
        reads.MapGet("/{id:guid}", GetAsync).WithSummary("Consultar um usuário").ProducesProblem(404);
        writes.MapPost("", CreateAsync).WithSummary("Criar um usuário").ProducesProblem(400).ProducesProblem(409).ProducesProblem(422)
            .WithDescription("Apenas Admin pode criar contas de acesso. Informe username, password de 15 a 1024 caracteres e role (Customer ou Admin). " +
                "Para Customer, informe um customerId de GET /api/v1/customers ou omita o campo para criar o cliente comercial junto com a conta. Use id em /users/{id} e customerId em /orders.");
        writes.MapPut("/{id:guid}", UpdateAsync).WithSummary("Atualizar um usuário").ProducesProblem(400)
            .ProducesProblem(404).ProducesProblem(409).ProducesProblem(422)
            .WithDescription("Informe username e role. Omita password para manter a senha e customerId para manter o vínculo atual de Customer. Uma alteração invalida os tokens anteriores.");
        writes.MapDelete("/{id:guid}", DeleteAsync).WithSummary("Excluir um usuário").ProducesProblem(404).ProducesProblem(409);
    }

    private static async Task<Results<Ok<UserResponse[]>, ProblemHttpResult>> ListAsync(IUserAccounts users,
        CancellationToken ct, int page = 1, int pageSize = 20)
    {
        var offset = ((long)page - 1) * pageSize;
        if (page < 1 || pageSize is < 1 or > 100 || offset > int.MaxValue)
            return new ValidationError(new Dictionary<string, string[]>
                { ["pagination"] = ["Informe uma página válida e pageSize entre 1 e 100."] }).ToProblem();
        return TypedResults.Ok(await users.ListAsync((int)offset, pageSize, ct));
    }

    private static async Task<Results<Ok<UserResponse>, ProblemHttpResult>> GetAsync(Guid id, IUserAccounts users,
        CancellationToken ct) => (await users.GetAsync(id, ct)).ToOk();

    private static async Task<Results<Created<UserResponse>, ProblemHttpResult>> CreateAsync(CreateUserRequest body,
        IUserAccounts users, HttpRequest request, CancellationToken ct)
    {
        var changes = UserChanges.From(body);
        if (changes.Error is { } invalid)
            return invalid.ToProblem();
        var result = await users.CreateAsync(changes.Value, ct);
        if (result.Error is { } error)
            return error.ToProblem();

        var location = $"{request.PathBase}{request.Path.Value?.TrimEnd('/')}/{result.Value.Id}";
        return TypedResults.Created(location, result.Value);
    }

    private static async Task<Results<Ok<UserResponse>, ProblemHttpResult>> UpdateAsync(Guid id, UpdateUserRequest body,
        IUserAccounts users, CancellationToken ct)
    {
        var changes = UserChanges.From(body);
        if (changes.Error is { } invalid)
            return invalid.ToProblem();
        return (await users.UpdateAsync(id, changes.Value, ct)).ToOk();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(Guid id, IUserAccounts users,
        CancellationToken ct)
    {
        var result = await users.DeleteAsync(id, ct);
        if (result.Error is { } error)
            return error.ToProblem();
        return TypedResults.NoContent();
    }
}
