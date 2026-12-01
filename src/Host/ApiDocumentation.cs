using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Nstech.Modules.Identity.Application;
using Nstech.Shared.Core.Security;
using Scalar.AspNetCore;
using System.Text.Json.Nodes;

namespace Nstech.Host;

internal static class ApiDocumentation
{
    private const string BearerScheme = "Bearer";

    internal static void AddHostApiDocumentation(this IServiceCollection services)
    {
        // https://dotnet.github.io/aspnet-api-versioning/aspnet-core/docs/overview.html
        services.AddApiVersioning(options =>
        {
            options.ApiVersionReader = new UrlSegmentApiVersionReader();
            options.ReportApiVersions = true;
        })
        .AddApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'VVV";
            options.SubstituteApiVersionInUrl = true;
        })
        .AddOpenApi(options => options.Document
            .AddSchemaTransformer((schema, context, _) =>
            {
                var type = context.JsonTypeInfo.Type;
                if ((type == typeof(CreateUserRequest) || type == typeof(UpdateUserRequest) || type == typeof(UserResponse)) &&
                    schema.Properties?.TryGetValue("role", out var property) == true && property is OpenApiSchema role)
                {
                    role.Enum = [JsonValue.Create(AuthRoles.Customer)!, JsonValue.Create(AuthRoles.Admin)!];
                    role.Description = "Customer opera pedidos do cliente vinculado à conta. Admin gerencia usuários e pedidos de qualquer cliente.";
                }
                return Task.CompletedTask;
            })
            .AddDocumentTransformer<BearerSecuritySchemeTransformer>()
            .AddOperationTransformer<BearerRequirementOperationTransformer>());
    }

    internal static void MapHostApiDocumentation(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("ApiDocs:Enabled"))
            return;

        app.MapOpenApi().WithDocumentPerVersion().AllowAnonymous().DisableRateLimiting();
        app.MapScalarApiReference(options => options
            .WithTitle("Order Service")
            .AddDocument("v1", "Order Service v1")
            .AddPreferredSecuritySchemes([BearerScheme])
            .DisableAgent())
            .AllowAnonymous().DisableRateLimiting();
    }

    private sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
    {
        public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes[BearerScheme] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            };
            return Task.CompletedTask;
        }
    }

    private sealed class BearerRequirementOperationTransformer : IOpenApiOperationTransformer
    {
        public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
        {
            if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
                return Task.CompletedTask;

            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = []
            });
            return Task.CompletedTask;
        }
    }
}
