using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Shouldly;
using static Nstech.Integration.Tests.ApiTestClient;

namespace Nstech.Integration.Tests;

public sealed class CustomerAndProductApiTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task CustomerCanExistWithoutLoginAndLinkedAccountsRestrictDeletion()
    {
        await using var app = await fixture.StartAsync();
        using var admin = await LoginAsync(app, Admin);
        using var customerLogin = await LoginAsync(app, CustomerA);
        using var created = await admin.PostAsJsonAsync("/api/v1/customers", new { name = "  Transportadora Sul  " }, Ct);
        await AssertStatusAsync(created, HttpStatusCode.Created);
        var customer = await JsonAsync(created);
        var id = customer.GetProperty("customerId").GetGuid();
        customer.GetProperty("name").GetString().ShouldBe("Transportadora Sul");
        var path = $"/customers/{id}";
        created.Headers.Location!.ToString().ShouldBe($"/api/v1{path}");
        var all = await admin.GetFromJsonAsync<JsonElement>("/customers", Ct);
        all.EnumerateArray().Single(c => c.GetProperty("customerId").GetGuid() == id)
            .GetProperty("username").ValueKind.ShouldBe(JsonValueKind.Null);
        using var other = await customerLogin.GetAsync(path, Ct);
        await AssertStatusAsync(other, HttpStatusCode.NotFound);
        using var changed = await admin.PutAsJsonAsync(path, new { name = "Transportadora Norte" }, Ct);
        await AssertStatusAsync(changed, HttpStatusCode.OK);
        (await admin.GetFromJsonAsync<JsonElement>(path, Ct)).GetProperty("name").GetString().ShouldBe("Transportadora Norte");

        var credentials = new DemoCredentials("transportadora.sul", "Senha de teste da transportadora");
        using var linked = await admin.PostAsJsonAsync("/users", new { credentials.Username, credentials.Password, role = "Customer", customerId = id }, Ct);
        await AssertStatusAsync(linked, HttpStatusCode.Created);
        using var mine = await LoginAsync(app, credentials);
        using var own = await mine.GetAsync(path, Ct);
        await AssertStatusAsync(own, HttpStatusCode.OK);
        using var inUse = await admin.DeleteAsync(path, Ct);
        await AssertStatusAsync(inUse, HttpStatusCode.Conflict);
        using var unlink = await admin.DeleteAsync(linked.Headers.Location, Ct);
        await AssertStatusAsync(unlink, HttpStatusCode.NoContent);
        using var deleted = await admin.DeleteAsync(path, Ct);
        await AssertStatusAsync(deleted, HttpStatusCode.NoContent);
        using var absent = await admin.GetAsync(path, Ct);
        await AssertStatusAsync(absent, HttpStatusCode.NotFound);
        using var missingLink = await admin.PostAsJsonAsync("/users", new { credentials.Username, credentials.Password, role = "Customer", customerId = id }, Ct);
        await AssertStatusAsync(missingLink, HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task ProductChangesPreservePricesAndStockInExistingOrders()
    {
        await using var app = await fixture.StartAsync();
        using var admin = await LoginAsync(app, Admin);
        using var newCustomer = await admin.PostAsJsonAsync("/customers", new { name = "Cliente comercial" }, Ct);
        var customerId = (await JsonAsync(newCustomer)).GetProperty("customerId").GetGuid();
        using var created = await admin.PostAsJsonAsync("/api/v1/products",
            new { name = "Palete", unitPrice = 24.5m, currency = "brl", initialQuantity = 3 }, Ct);
        await AssertStatusAsync(created, HttpStatusCode.Created);
        var id = (await JsonAsync(created)).GetProperty("productId").GetGuid();
        var path = $"/products/{id}";
        created.Headers.Location!.ToString().ShouldBe($"/api/v1{path}");
        (await app.ReadStockAsync(id)).ShouldBe(3);
        var items = new[] { new { productId = id, quantity = 2 } };
        using var invalidCustomer = await admin.PostAsJsonAsync("/orders", new { customerId = Guid.NewGuid(), currency = "BRL", items }, Ct);
        await AssertStatusAsync(invalidCustomer, HttpStatusCode.UnprocessableEntity);
        var order = new { customerId, currency = "BRL", items };
        using var placed = await admin.PostAsJsonAsync("/orders", order, Ct);
        await AssertStatusAsync(placed, HttpStatusCode.Created);
        using var linked = await admin.DeleteAsync($"/customers/{customerId}", Ct);
        await AssertStatusAsync(linked, HttpStatusCode.Conflict);
        using var edited = await admin.PutAsJsonAsync(path, new { name = "Palete novo", unitPrice = 30m, currency = "USD" }, Ct);
        await AssertStatusAsync(edited, HttpStatusCode.OK);
        var updated = await admin.GetFromJsonAsync<JsonElement>(path, Ct);
        updated.GetProperty("unitPrice").GetDecimal().ShouldBe(30m);
        updated.GetProperty("currency").GetString().ShouldBe("USD");
        (await app.ReadStockAsync(id)).ShouldBe(3);
        using var removed = await admin.DeleteAsync(path, Ct);
        await AssertStatusAsync(removed, HttpStatusCode.NoContent);
        using var missing = await admin.GetAsync(path, Ct);
        await AssertStatusAsync(missing, HttpStatusCode.NotFound);
        var active = await admin.GetFromJsonAsync<JsonElement>("/products", Ct);
        active.EnumerateArray().Any(p => p.GetProperty("productId").GetGuid() == id).ShouldBeFalse();
        using var rejected = await admin.PostAsJsonAsync("/orders", order, Ct);
        await AssertStatusAsync(rejected, HttpStatusCode.UnprocessableEntity);
        (await JsonAsync(rejected)).GetProperty("code").GetString().ShouldBe("product.not_found");
        using var confirmed = await admin.PostAsync($"{placed.Headers.Location}/confirm", null, Ct);
        await AssertStatusAsync(confirmed, HttpStatusCode.OK);
        (await JsonAsync(confirmed)).GetProperty("total").GetDecimal().ShouldBe(49m);
        (await app.ReadStockAsync(id)).ShouldBe(1);
        using var canceled = await admin.PostAsync($"{placed.Headers.Location}/cancel", null, Ct);
        await AssertStatusAsync(canceled, HttpStatusCode.OK);
        (await app.ReadStockAsync(id)).ShouldBe(3);
    }

    [Theory]
    [InlineData("customers")]
    [InlineData("products")]
    public async Task WritesRequireAdminAndValidateFields(string resource)
    {
        await using var app = await fixture.StartAsync();
        using var guest = app.CreateClient();
        using var customer = await LoginAsync(app, CustomerA);
        using var admin = await LoginAsync(app, Admin);
        var path = $"/api/v1/{resource}";
        var id = Guid.NewGuid();
        var invalid = new { name = " ", unitPrice = -1, currency = "XYZ", initialQuantity = -1 };
        using var anonymous = await guest.PostAsJsonAsync(path, invalid, Ct);
        await AssertStatusAsync(anonymous, HttpStatusCode.Unauthorized);
        using var post = await customer.PostAsJsonAsync(path, invalid, Ct);
        using var put = await customer.PutAsJsonAsync($"{path}/{id}", invalid, Ct);
        using var delete = await customer.DeleteAsync($"{path}/{id}", Ct);
        foreach (var denied in new[] { post, put, delete })
            await AssertStatusAsync(denied, HttpStatusCode.Forbidden);
        using var bad = await admin.PostAsJsonAsync(path, invalid, Ct);
        await AssertStatusAsync(bad, HttpStatusCode.BadRequest);
        var errors = (await JsonAsync(bad)).GetProperty("errors");
        errors.TryGetProperty("name", out _).ShouldBeTrue();
        if (resource == "products")
            errors.EnumerateObject().Select(e => e.Name).Order().ShouldBe(["currency", "initialQuantity", "name", "unitPrice"]);
        using var absent = await admin.DeleteAsync($"{path}/{id}", Ct);
        await AssertStatusAsync(absent, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FailedAccountCreationRollsBackItsImplicitCustomer()
    {
        await using var app = await fixture.StartAsync();
        using var admin = await LoginAsync(app, Admin);
        var before = await admin.GetFromJsonAsync<JsonElement>("/customers", Ct);
        using var duplicate = await admin.PostAsJsonAsync("/users", new
        {
            username = CustomerA.Username, password = CustomerA.Password, role = "Customer"
        }, Ct);
        await AssertStatusAsync(duplicate, HttpStatusCode.Conflict);
        var after = await admin.GetFromJsonAsync<JsonElement>("/customers", Ct);
        JsonElement.DeepEquals(before, after).ShouldBeTrue();
    }
}
