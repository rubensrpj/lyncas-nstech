using Asp.Versioning;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Nstech.Modules.Catalog.Api;
using Nstech.Modules.Customers.Api;
using Nstech.Modules.Identity.Api;
using Nstech.Modules.Inventory.Api;
using Nstech.Shared.Api;
using Nstech.Modules.Orders.Api;
using Nstech.Shared.Core.Security;
using Nstech.Shared.Infrastructure;

namespace Nstech.Host;

internal static class HostEndpoints
{
    internal static void MapHostEndpoints(this WebApplication app)
    {
        var v1 = app.NewVersionedApi().MapGroup("/api/v{version:apiVersion}").HasApiVersion(1.0)
            .RequireAuthorization();
        var aliases = app.MapGroup("").RequireAuthorization().ExcludeFromDescription();

        foreach (var group in new[] { v1, aliases })
        {
            group.MapAuthEndpoints(app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Auth:SeedDemoUsers"));
            group.MapUserEndpoints();
            group.MapOrderEndpoints();

            var lookups = group.MapGroup("")
                .RequireAuthorization(policy => policy.RequireRole(AuthRoles.Admin, AuthRoles.Customer))
                .RequireRateLimiting(ApiRateLimits.Read);
            var adminWrites = group.MapGroup("")
                .RequireAuthorization(policy => policy.RequireRole(AuthRoles.Admin))
                .RequireRateLimiting(ApiRateLimits.Write);
            lookups.MapCustomerEndpoints(adminWrites);
            lookups.MapProductEndpoints(adminWrites);
            lookups.MapStockEndpoints();
            lookups.MapCurrencyEndpoints();
        }

        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous().DisableRateLimiting();
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(PostgresContexts.ReadinessTag)
        }).AllowAnonymous().DisableRateLimiting();

        app.MapHostApiDocumentation();
    }
}
