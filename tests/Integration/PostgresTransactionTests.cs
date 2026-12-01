using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Nstech.Shared.Core.Results;
using Nstech.Shared.Infrastructure;
using Shouldly;

namespace Nstech.Integration.Tests;

public sealed class PostgresTransactionTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task FiveContextsShareOneCommitOrRollback()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var app = await fixture.StartAsync();
        await using var connection = new NpgsqlConnection(app.ConnectionString);
        var options = new DbContextOptionsBuilder().UseNpgsql(connection).Options;
        const int contextCount = 5;
        var contexts = Enumerable.Range(0, contextCount).Select(_ => new DbContext(options)).ToArray();

        try
        {
            await contexts[0].Database.ExecuteSqlRawAsync("CREATE TABLE transaction_probe (context_id integer PRIMARY KEY)", ct);
            var transaction = new PostgresTransaction(contexts[0], contexts[1..]);
            var rejected = new Error("test.rejected", "Rejeição após as gravações.", ErrorType.BusinessRule);

            await using var reader = new NpgsqlConnection(app.ConnectionString);
            await reader.OpenAsync(ct);
            await using var count = new NpgsqlCommand("SELECT count(*) FROM transaction_probe", reader);

            (await transaction.ExecuteAsync(async token =>
            {
                await WriteAsync(contexts, token);
                return rejected;
            }, ct)).ShouldBe(rejected);
            ((long)(await count.ExecuteScalarAsync(ct))!).ShouldBe(0);
            contexts.ShouldAllBe(context => context.Database.CurrentTransaction == null);

            (await transaction.ExecuteAsync(async token =>
            {
                await WriteAsync(contexts, token);
                return null;
            }, ct)).ShouldBeNull();
            ((long)(await count.ExecuteScalarAsync(ct))!).ShouldBe(contextCount);
            contexts.ShouldAllBe(context => context.Database.CurrentTransaction == null);
        }
        finally
        {
            foreach (var context in contexts)
                await context.DisposeAsync();
        }
    }

    private static async Task WriteAsync(DbContext[] contexts, CancellationToken cancellationToken)
    {
        var transaction = contexts[0].Database.CurrentTransaction!.GetDbTransaction();
        for (var index = 0; index < contexts.Length; index++)
        {
            var context = contexts[index];
            ReferenceEquals(context.Database.CurrentTransaction?.GetDbTransaction(), transaction).ShouldBeTrue();
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO transaction_probe (context_id) VALUES ({index})", cancellationToken);
        }
    }
}
