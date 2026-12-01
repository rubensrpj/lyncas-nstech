using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Nstech.Modules.Identity.Application;
using Nstech.Shared.Api;

namespace Nstech.Modules.Identity.Api;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this RouteGroupBuilder api, bool showDemoLogin)
    {
        var description = "Entre com username e password. Copie o accessToken da resposta para Bearer no Scalar. " +
            "Admin gerencia contas em Users e pode confirmar pedidos. Customer opera os pedidos do cliente vinculado à conta.";
        if (showDemoLogin)
            description += "\n\nLogin padrão de demonstração em Development:\n```json\n{\"username\":\"admin\",\"password\":\"administrador123\"}\n```";

        api.MapPost("/auth/token", LoginAsync).WithTags("Auth").AllowAnonymous()
            .WithSummary("Entrar com uma conta de usuário").WithDescription(description)
            .RequireRateLimiting(IdentityModule.LoginRateLimit)
            .ProducesProblem(400).ProducesProblem(401);
    }

    private static async Task<Results<Ok<TokenResponse>, ProblemHttpResult>> LoginAsync(
        LoginRequest request, IssueTokenHandler loginHandler,
        HttpContext context, CancellationToken cancellationToken)
    {
        var result = await loginHandler.HandleAsync(request, cancellationToken);
        if (result.IsSuccess)
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.Pragma = "no-cache";
        }

        return result.ToOk();
    }
}
