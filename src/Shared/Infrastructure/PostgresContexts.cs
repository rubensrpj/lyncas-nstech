using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nstech.Shared.Core.Results;

namespace Nstech.Shared.Infrastructure;

public static class PostgresContexts
{
    public const string ReadinessTag = "ready";

    public static async Task SaveChangesWithConcurrencyCheckAsync(this DbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            context.ChangeTracker.Clear();
            throw new ConcurrencyConflictException(exception);
        }
    }

    public static async Task MigratePostgresAsync<TContext>(
        this IServiceProvider services, CancellationToken cancellationToken) where TContext : DbContext
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        await context.Database.MigrateAsync(cancellationToken);
    }

    private const string MigrationsHistoryTable = "__ef_migrations_history";

    public static IServiceCollection AddPostgresContextWithSharedConnection<TContext>(this IServiceCollection services,
        string? historySchema = null, Action<DbContextOptionsBuilder>? configure = null)
        where TContext : DbContext =>
        services.AddDbContext<TContext>((provider, options) =>
        {
            options.UseNpgsql(provider.GetRequiredService<DbConnection>(), postgres =>
            {
                if (historySchema is not null)
                    postgres.MigrationsHistoryTable(MigrationsHistoryTable, historySchema);
            }).UseSnakeCaseNamingConvention();
            configure?.Invoke(options);
        });

    public static IServiceCollection AddPostgresContext<TContext>(
        this IServiceCollection services,
        string connectionString,
        string schema,
        Action<DbContextOptionsBuilder>? configure = null)
        where TContext : DbContext
    {
        return services.AddDbContext<TContext>(options =>
        {
            options.UseNpgsql(connectionString, postgres => postgres.EnableRetryOnFailure()
                    .MigrationsHistoryTable(MigrationsHistoryTable, schema))
                .UseSnakeCaseNamingConvention();
            configure?.Invoke(options);
        });
    }
}
