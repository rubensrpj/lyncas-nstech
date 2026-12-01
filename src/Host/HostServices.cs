using System.Data.Common;
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;
using Nstech.Host.Persistence;
using Nstech.Modules.Catalog.Application;
using Nstech.Modules.Identity;
using Nstech.Modules.Identity.Application;
using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Orders.Infrastructure.Persistence;
using Nstech.Shared.Infrastructure;

namespace Nstech.Host;

internal static class HostServices
{
    internal static void AddHttpServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHostErrors();
        services.AddHostRateLimiter(configuration);
        services.AddHostApiDocumentation();

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            foreach (var proxy in configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
                options.KnownProxies.Add(IPAddress.Parse(proxy));
        });
    }

    internal static async Task ApplyDatabaseMigrationsAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await services.MigrateIdentityDatabaseAsync(cancellationToken);
        await services.MigratePostgresAsync<CommerceMigrationsDbContext>(cancellationToken);
    }

    internal static void AddCommercePersistence(this IServiceCollection services, string connectionString)
    {
        services.AddScoped<DbConnection>(_ => new NpgsqlConnection(connectionString));
        services.AddPostgresContext<CommerceMigrationsDbContext>(connectionString, CommerceMigrationsDbContext.HistorySchema);
        services.AddHealthChecks().AddDbContextCheck<OrdersDbContext>("commerce", tags: [PostgresContexts.ReadinessTag]);

        services.AddScoped<IOrderTransitionTransaction, OrderTransitionTransaction>();
        services.AddScoped<IUserAccountTransaction, UserAccountTransaction>();
        services.AddScoped<IProductRegistration, ProductRegistration>();
    }
}
