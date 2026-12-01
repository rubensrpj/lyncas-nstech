using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nstech.Modules.Identity.Infrastructure;
using Shouldly;
using static Nstech.Integration.Tests.ApiTestClient;

namespace Nstech.Integration.Tests;

public sealed class UserApiTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private const string Users = "/api/v1/users";
    private static readonly DemoCredentials NewCustomer = new("novo.cliente", "Senha de teste do cliente");

    [Fact]
    public async Task AdminManagesAccountAndOldTokensStopWorking()
    {
        await using var app = await fixture.StartAsync();
        using var admin = await LoginAsync(app, Admin);
        var body = new { NewCustomer.Username, NewCustomer.Password, role = "Customer" };
        using var created = await admin.PostAsJsonAsync(Users, body, Ct);
        await AssertStatusAsync(created, HttpStatusCode.Created);
        var account = await JsonAsync(created);
        account.EnumerateObject().Select(p => p.Name).Order().ShouldBe(["customerId", "id", "role", "username"]);
        var customerId = account.GetProperty("customerId").GetGuid();
        customerId.ShouldNotBe(Guid.Empty);
        var url = $"{Users}/{account.GetProperty("id").GetGuid()}";
        created.Headers.Location!.ToString().ShouldBe(url);
        JsonElement.DeepEquals(account, await admin.GetFromJsonAsync<JsonElement>(url, Ct)).ShouldBeTrue();
        var page = await admin.GetFromJsonAsync<JsonElement>("/users?page=1&pageSize=1", Ct);
        page.GetArrayLength().ShouldBe(1);

        using var customer = await LoginAsync(app, NewCustomer);
        var own = await customer.GetFromJsonAsync<JsonElement>("/customers", Ct);
        own[0].GetProperty("customerId").GetGuid().ShouldBe(customerId);
        var renamed = NewCustomer with { Username = "cliente.renomeado" };
        using var update = await admin.PutAsJsonAsync(url, new { renamed.Username, role = "Customer" }, Ct);
        await AssertStatusAsync(update, HttpStatusCode.OK);
        (await JsonAsync(update)).GetProperty("customerId").GetGuid().ShouldBe(customerId);
        using var revoked = await customer.GetAsync("/orders", Ct);
        await AssertStatusAsync(revoked, HttpStatusCode.Unauthorized);

        using var renamedClient = await LoginAsync(app, renamed);
        var replacement = renamed with { Password = "Uma outra senha para o teste" };
        using var reset = await admin.PutAsJsonAsync(url, new { replacement.Username, replacement.Password, role = "Customer" }, Ct);
        await AssertStatusAsync(reset, HttpStatusCode.OK);
        using var revokedPassword = await renamedClient.GetAsync("/orders", Ct);
        await AssertStatusAsync(revokedPassword, HttpStatusCode.Unauthorized);
        using var wrongPassword = await customer.PostAsJsonAsync("/auth/token", renamed, Ct);
        await AssertStatusAsync(wrongPassword, HttpStatusCode.Unauthorized);
        using var current = await LoginAsync(app, replacement);
        using var deleted = await admin.DeleteAsync(url, Ct);
        await AssertStatusAsync(deleted, HttpStatusCode.NoContent);
        using var revokedDelete = await current.GetAsync("/orders", Ct);
        await AssertStatusAsync(revokedDelete, HttpStatusCode.Unauthorized);
        using var missing = await admin.GetAsync(url, Ct);
        await AssertStatusAsync(missing, HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(false, HttpStatusCode.Unauthorized)]
    [InlineData(true, HttpStatusCode.Forbidden)]
    public async Task AllUserOperationsRequireAnAdmin(bool authenticated, HttpStatusCode expected)
    {
        await using var app = await fixture.StartAsync();
        using var client = authenticated ? await LoginAsync(app, CustomerA) : app.CreateClient();
        var url = $"{Users}/{Guid.NewGuid()}";
        var body = new { username = "intruso", password = NewCustomer.Password, role = "Admin" };
        using var list = await client.GetAsync(Users, Ct);
        using var get = await client.GetAsync(url, Ct);
        using var create = await client.PostAsJsonAsync(Users, body, Ct);
        using var put = await client.PutAsJsonAsync(url, body, Ct);
        using var delete = await client.DeleteAsync(url, Ct);
        foreach (var response in new[] { list, get, create, put, delete })
            await AssertStatusAsync(response, expected);
    }

    [Fact]
    public async Task UserValidationUniquenessAndLastAdminAreEnforced()
    {
        await using var app = await fixture.StartAsync();
        using var admin = await LoginAsync(app, Admin);
        var invalid = new { username = " ", role = "Owner", customerId = Guid.Empty, password = "curta" };
        using var rejected = await admin.PostAsJsonAsync(Users, invalid, Ct);
        await AssertStatusAsync(rejected, HttpStatusCode.BadRequest);
        (await JsonAsync(rejected)).GetProperty("errors").EnumerateObject().Select(p => p.Name).Order()
            .ShouldBe(["customerId", "password", "role", "username"]);

        using var duplicate = await admin.PostAsJsonAsync(Users,
            new { username = " ADMIN ", role = "Admin", password = NewCustomer.Password }, Ct);
        await AssertStatusAsync(duplicate, HttpStatusCode.Conflict);
        (await JsonAsync(duplicate)).GetProperty("code").GetString().ShouldBe("user.username_taken");

        var accounts = await admin.GetFromJsonAsync<JsonElement>(Users, Ct);
        var adminId = accounts.EnumerateArray().Single(u => u.GetProperty("role").GetString() == "Admin").GetProperty("id").GetGuid();
        var url = $"{Users}/{adminId}";
        using var demote = await admin.PutAsJsonAsync(url, new { Admin.Username, role = "Customer" }, Ct);
        using var delete = await admin.DeleteAsync(url, Ct);
        foreach (var response in new[] { demote, delete })
        {
            await AssertStatusAsync(response, HttpStatusCode.Conflict);
            (await JsonAsync(response)).GetProperty("code").GetString().ShouldBe("user.last_admin");
        }

        var demoId = accounts.EnumerateArray().Single(u => u.GetProperty("username").GetString() == CustomerA.Username).GetProperty("id").GetGuid();
        using var removed = await admin.DeleteAsync($"{Users}/{demoId}", Ct);
        await AssertStatusAsync(removed, HttpStatusCode.NoContent);
        await using var scope = app.Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync(Ct);
        using var login = await admin.PostAsJsonAsync("/auth/token", CustomerA, Ct);
        await AssertStatusAsync(login, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ConcurrentDeletionsPreserveOneAdministrator()
    {
        await using var app = await fixture.StartAsync();
        using var first = await LoginAsync(app, Admin);
        var existing = await first.GetFromJsonAsync<JsonElement>(Users, Ct);
        var firstId = existing.EnumerateArray().Single(user => user.GetProperty("role").GetString() == "Admin").GetProperty("id").GetGuid();
        using var created = await first.PostAsJsonAsync(Users, new { NewCustomer.Username, NewCustomer.Password, role = "Admin" }, Ct);
        await AssertStatusAsync(created, HttpStatusCode.Created);
        using var second = await LoginAsync(app, NewCustomer);

        var responses = await Task.WhenAll(first.DeleteAsync($"{Users}/{firstId}", Ct),
            second.DeleteAsync(created.Headers.Location, Ct));
        using var firstDeletion = responses[0];
        using var secondDeletion = responses[1];
        responses.Select(response => response.StatusCode).Order().ShouldBe([HttpStatusCode.NoContent, HttpStatusCode.Conflict]);
        var survivor = firstDeletion.IsSuccessStatusCode ? second : first;
        var remaining = await survivor.GetFromJsonAsync<JsonElement>(Users, Ct);
        remaining.EnumerateArray().Count(user => user.GetProperty("role").GetString() == "Admin").ShouldBe(1);
    }

    [Fact]
    public async Task DemotedAdminLosesAdministrativeAccess()
    {
        await using var app = await fixture.StartAsync();
        using var admin = await LoginAsync(app, Admin);
        using var create = await admin.PostAsJsonAsync(Users, new { NewCustomer.Username, NewCustomer.Password, role = "Admin" }, Ct);
        await AssertStatusAsync(create, HttpStatusCode.Created);
        using var previous = await LoginAsync(app, NewCustomer);
        using var demote = await admin.PutAsJsonAsync(create.Headers.Location, new { NewCustomer.Username, role = "Customer" }, Ct);
        await AssertStatusAsync(demote, HttpStatusCode.OK);
        using var old = await previous.GetAsync(Users, Ct);
        await AssertStatusAsync(old, HttpStatusCode.Unauthorized);
        using var current = await LoginAsync(app, NewCustomer);
        using var denied = await current.GetAsync(Users, Ct);
        await AssertStatusAsync(denied, HttpStatusCode.Forbidden);
    }
}
