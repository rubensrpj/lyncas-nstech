using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Nstech.Modules.Identity.Application;
using Nstech.Modules.Identity.Infrastructure;
using Nstech.Shared.Infrastructure;
using Nstech.Shared.Core.Security;

namespace Nstech.Modules.Identity;

public static class IdentityModule
{
    public const string LoginRateLimit = "auth";

    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var seedUsers = environment.IsDevelopment() && configuration.GetValue<bool>("Auth:SeedDemoUsers");
        services.AddPostgresContextWithSharedConnection<IdentityDbContext>(IdentityDbContext.Schema, options =>
        {
            if (seedUsers)
            {
                // https://learn.microsoft.com/ef/core/modeling/data-seeding
                options.UseSeeding((context, _) => DemoUserSeeder.Seed((IdentityDbContext)context))
                    .UseAsyncSeeding((context, _, ct) => DemoUserSeeder.SeedAsync((IdentityDbContext)context, ct));
            }
        });

        services.AddIdentityJwt(configuration, environment);
        services.AddHealthChecks().AddDbContextCheck<IdentityDbContext>(IdentityDbContext.Schema, tags: [PostgresContexts.ReadinessTag]);
        services.AddScoped<IUserCredentialStore, PostgresUserCredentialStore>();
        services.AddScoped<ICustomerAccountNames, CustomerQueries>();
        services.AddScoped<IUserAccounts, PostgresUserAccounts>();
        services.AddScoped<IssueTokenHandler>();
        services.AddScoped<IValidator<LoginRequest>, IssueTokenValidator>();
        return services;
    }

    public static Task MigrateIdentityDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken) =>
        services.MigratePostgresAsync<IdentityDbContext>(cancellationToken);
}
