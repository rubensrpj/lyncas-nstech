using Nstech.Modules.Inventory.Application;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Nstech.Modules.Identity.Infrastructure;
using Nstech.Modules.Orders.Domain.Orders;
using Shouldly;
using static Nstech.Integration.Tests.ApiTestClient;

namespace Nstech.Integration.Tests;

public sealed class OrderApiTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static readonly Guid s_customerAId = new("c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6a1");
    private static readonly Guid s_customerBId = new("c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6b2");
    private static readonly Guid s_productId = new("a3c94c63-4c60-4a83-87ba-6f97a261f101");
    private static readonly Guid s_scarceProductId = new("a3c94c63-4c60-4a83-87ba-6f97a261f102");
    private static readonly Guid s_usdProductId = new("a3c94c63-4c60-4a83-87ba-6f97a261f103");
    private static readonly DemoCredentials s_customerB = new("cliente.b", "OrderDemo-ClienteB!2026");

    [Theory]
    [InlineData("")]
    [InlineData("/api/v1")]
    public async Task OrderInputsCanBeDiscoveredWithTheCallersToken(string prefix)
    {
        await using var app = await fixture.StartAsync();
        using var anonymous = app.CreateClient();
        using var customer = await LoginAsync(app, s_customerB);
        using var admin = await LoginAsync(app, Admin);

        foreach (var route in new[] { "customers", "products", "currencies", "stock" })
        {
            using var denied = await anonymous.GetAsync($"{prefix}/{route}", Ct);
            await AssertStatusAsync(denied, HttpStatusCode.Unauthorized);
        }

        var allCustomers = await admin.GetFromJsonAsync<JsonElement>($"{prefix}/customers", Ct);
        allCustomers.EnumerateArray().Select(row => row.GetProperty("customerId").GetGuid())
            .ShouldBe([s_customerAId, s_customerBId]);
        var ownCustomers = await customer.GetFromJsonAsync<JsonElement>($"{prefix}/customers", Ct);
        var own = ownCustomers.EnumerateArray().Single();
        own.GetProperty("customerId").GetGuid().ShouldBe(s_customerBId);
        own.GetProperty("username").GetString().ShouldBe(s_customerB.Username);
        own.EnumerateObject().Select(property => property.Name).Order().ShouldBe(["customerId", "name", "username"]);

        var products = await customer.GetFromJsonAsync<JsonElement>($"{prefix}/products", Ct);
        var product = products.EnumerateArray().Single(row => row.GetProperty("currency").GetString() == "USD");
        product.GetProperty("name").GetString().ShouldBe("Shipping kit");
        var stock = await customer.GetFromJsonAsync<JsonElement>($"{prefix}/stock", Ct);
        var balance = stock.EnumerateArray().Single(row => row.GetProperty("productId").GetGuid() == s_usdProductId);
        balance.GetProperty("availableQuantity").GetInt32().ShouldBe(50);
        var currencies = await customer.GetFromJsonAsync<string[]>($"{prefix}/currencies", Ct);
        currencies.ShouldNotBeNull();
        currencies.ShouldContain("EUR");
        var currency = product.GetProperty("currency").GetString()!;
        currencies.ShouldContain(currency);

        using var created = await customer.PostAsJsonAsync($"{prefix}/orders", new
        {
            customerId = own.GetProperty("customerId").GetGuid(),
            currency,
            items = new[] { new { productId = product.GetProperty("productId").GetGuid(), quantity = 1 } }
        }, Ct);
        await AssertStatusAsync(created, HttpStatusCode.Created);
        (await JsonAsync(created)).GetProperty("total").GetDecimal().ShouldBe(product.GetProperty("unitPrice").GetDecimal());
    }

    [Fact]
    public async Task StockLookupShowsZeroAfterConfirmationAndRestoredStockAfterCancellation()
    {
        await using var app = await fixture.StartAsync();
        using var admin = await LoginAsync(app, Admin);
        using var customer = await LoginAsync(app, CustomerA);
        var order = await CreateAsync(customer, s_customerAId, [new(s_scarceProductId, 1)]);
        var id = order.GetProperty("id").GetGuid();
        var lookup = $"/api/v1/stock?productId={s_scarceProductId}";

        using var confirmed = await admin.PostAsync($"/orders/{id}/confirm", null, Ct);
        await AssertStatusAsync(confirmed, HttpStatusCode.OK);
        var stock = await customer.GetFromJsonAsync<JsonElement>(lookup, Ct);
        var row = stock.EnumerateArray().Single();
        row.GetProperty("productId").GetGuid().ShouldBe(s_scarceProductId);
        row.GetProperty("availableQuantity").GetInt32().ShouldBe(0);

        using var canceled = await customer.PostAsync($"/orders/{id}/cancel", null, Ct);
        await AssertStatusAsync(canceled, HttpStatusCode.OK);
        stock = await customer.GetFromJsonAsync<JsonElement>(lookup, Ct);
        stock.EnumerateArray().Single().GetProperty("availableQuantity").GetInt32().ShouldBe(1);

        var missing = await admin.GetFromJsonAsync<JsonElement>($"/stock?productId={Guid.NewGuid()}", Ct);
        missing.GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task CompleteLifecycleWorksOnTheRoutesInTheBrief()
    {
        await using var app = await fixture.StartAsync();
        using var customer = await LoginAsync(app, CustomerA);
        using var admin = await LoginAsync(app, Admin);

        var order = await CreateAsync(customer, s_customerAId, [new(s_scarceProductId, 1), new(s_productId, 2)]);
        order.GetProperty("status").GetString().ShouldBe("Placed");
        order.GetProperty("total").GetDecimal().ShouldBe(44.80m);
        var id = order.GetProperty("id").GetGuid();
        (await app.ReadStockAsync(s_productId)).ShouldBe(100);

        using var confirmed = await admin.PostAsync($"/orders/{id}/confirm", null, Ct);
        using var confirmedAgain = await admin.PostAsync($"/orders/{id}/confirm", null, Ct);
        await AssertStatusAsync(confirmed, HttpStatusCode.OK);
        await AssertStatusAsync(confirmedAgain, HttpStatusCode.OK);
        (await JsonAsync(confirmed)).GetProperty("status").GetString().ShouldBe("Confirmed");
        (await app.ReadStockAsync(s_productId)).ShouldBe(98);

        using var detail = await customer.GetAsync($"/api/v1/orders/{id}", Ct);
        await AssertStatusAsync(detail, HttpStatusCode.OK);
        var persisted = await JsonAsync(detail);
        var items = persisted.GetProperty("items");
        JsonElement.DeepEquals(items, order.GetProperty("items")).ShouldBeTrue();
        items.GetArrayLength().ShouldBe(2);
        items[0].GetProperty("productId").GetGuid().ShouldBe(s_productId);
        items[0].GetProperty("subtotal").GetDecimal().ShouldBe(39.80m);
        items[1].GetProperty("subtotal").GetDecimal().ShouldBe(5m);
        detail.Headers.GetValues("api-supported-versions").ShouldContain("1.0");

        var timestamp = Uri.EscapeDataString(persisted.GetProperty("createdAt").GetString()!);
        using var list = await customer.GetAsync(
            $"/orders?customerId={s_customerAId}&status=Confirmed&from={timestamp}&to={timestamp}&page=1&pageSize=1", Ct);
        await AssertStatusAsync(list, HttpStatusCode.OK);
        var page = await JsonAsync(list);
        page.GetProperty("totalCount").GetInt32().ShouldBe(1);
        page.GetProperty("totalPages").GetInt32().ShouldBe(1);
        var summary = page.GetProperty("items")[0];
        summary.GetProperty("id").GetGuid().ShouldBe(id);
        summary.GetProperty("itemCount").GetInt32().ShouldBe(2);
        summary.GetProperty("currency").GetString().ShouldBe("BRL");
        summary.GetProperty("total").GetDecimal().ShouldBe(44.80m);

        using var canceled = await customer.PostAsync($"/orders/{id}/cancel", null, Ct);
        using var canceledAgain = await customer.PostAsync($"/orders/{id}/cancel", null, Ct);
        await AssertStatusAsync(canceled, HttpStatusCode.OK);
        await AssertStatusAsync(canceledAgain, HttpStatusCode.OK);
        (await JsonAsync(canceled)).GetProperty("status").GetString().ShouldBe("Canceled");
        (await app.ReadStockAsync(s_productId)).ShouldBe(100);
    }

    [Fact]
    public async Task AuthorizationEnforcesRoleAndCustomerOwnership()
    {
        await using var app = await fixture.StartAsync();
        using var anonymous = app.CreateClient();
        using var customer = await LoginAsync(app, CustomerA);
        using var other = await LoginAsync(app, s_customerB);
        using var admin = await LoginAsync(app, Admin);
        var order = await CreateAsync(customer, s_customerAId, [new(s_productId, 1)]);
        var id = order.GetProperty("id").GetGuid();

        using var unauthorized = await anonymous.GetAsync("/orders", Ct);
        await AssertProblemAsync(unauthorized, HttpStatusCode.Unauthorized, "auth.unauthorized");
        using var forbidden = await customer.PostAsync($"/orders/{id}/confirm", null, Ct);
        await AssertProblemAsync(forbidden, HttpStatusCode.Forbidden, "auth.forbidden");
        using var notFound = await other.GetAsync($"/orders/{id}", Ct);
        await AssertProblemAsync(notFound, HttpStatusCode.NotFound, "order.not_found");
        using var cancel = await other.PostAsync($"/orders/{id}/cancel", null, Ct);
        await AssertProblemAsync(cancel, HttpStatusCode.NotFound, "order.not_found");
        using var illicitList = await other.GetAsync($"/orders?customerId={s_customerAId}", Ct);
        await AssertProblemAsync(illicitList, HttpStatusCode.Forbidden, "order.forbidden");
        using var illicitCreate = await PostOrderAsync(other, s_customerAId, [new(s_productId, 1)]);
        await AssertProblemAsync(illicitCreate, HttpStatusCode.Forbidden, "order.forbidden");

        using var list = await other.GetAsync("/orders", Ct);
        await AssertStatusAsync(list, HttpStatusCode.OK);
        (await JsonAsync(list)).GetProperty("totalCount").GetInt32().ShouldBe(0);
        using var adminList = await admin.GetAsync("/orders", Ct);
        await AssertStatusAsync(adminList, HttpStatusCode.OK);
        (await JsonAsync(adminList)).GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task StartupAppliesMigrationsAndSeedsPersistedAccountsOnlyWhenEnabled()
    {
        await using var app = await fixture.StartAsync();
        using var client = app.CreateClient();
        (await app.CountUsersAsync()).ShouldBe(3L);
        await using (var scope = app.Factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync(Ct);
        (await app.CountUsersAsync()).ShouldBe(3L);
        using var entry = await LoginAsync(app, CustomerA with { Username = "  CLIENTE.A  " }, "/api/v1/auth/token");

        await using var disabled = await fixture.StartAsync(settings: new Dictionary<string, string> { ["Auth:SeedDemoUsers"] = "false" });
        using var guest = disabled.CreateClient();
        (await disabled.CountUsersAsync()).ShouldBe(0L);
        using var denied = await guest.PostAsJsonAsync("/auth/token", Admin, Ct);
        await AssertProblemAsync(denied, HttpStatusCode.Unauthorized, "auth.invalid_credentials");
    }

    [Fact]
    public async Task InvalidCredentialsAreGenericAndExpiredTokensAreRejected()
    {
        var key = new byte[32];
        Array.Fill(key, (byte)42);
        await using var app = await fixture.StartAsync(settings: new Dictionary<string, string> { ["Jwt:SigningKey"] = Convert.ToBase64String(key) });
        using var client = app.CreateClient();

        using var invalid = await client.PostAsJsonAsync("/auth/token", new { username = "" }, Ct);
        await AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "validation");
        (await JsonAsync(invalid)).GetProperty("errors").TryGetProperty("password", out _).ShouldBeTrue();

        using var missing = await client.PostAsJsonAsync("/auth/token", new { username = "unknown", password = "wrong" }, Ct);
        using var wrong = await client.PostAsJsonAsync("/auth/token", Admin with { Password = "wrong" }, Ct);
        await AssertProblemAsync(missing, HttpStatusCode.Unauthorized, "auth.invalid_credentials");
        await AssertProblemAsync(wrong, HttpStatusCode.Unauthorized, "auth.invalid_credentials");
        (await JsonAsync(missing)).GetProperty("detail").GetString().ShouldBe((await JsonAsync(wrong)).GetProperty("detail").GetString());

        var expired = new JwtSecurityToken("nstech-api", "nstech-api", [],
            DateTime.UtcNow.AddMinutes(-10), DateTime.UtcNow.AddMinutes(-5),
            new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(expired));
        using var unauthorized = await client.GetAsync("/orders", Ct);
        await AssertProblemAsync(unauthorized, HttpStatusCode.Unauthorized, "auth.unauthorized");
    }

    [Fact]
    public async Task ValidationStockAndVersionErrorsAreDocumented()
    {
        await using var app = await fixture.StartAsync();
        using var customer = await LoginAsync(app, CustomerA);

        await RejectCreationAsync(customer, [], HttpStatusCode.BadRequest, "validation");
        await RejectCreationAsync(customer, [new(s_productId, 0)], HttpStatusCode.BadRequest, "validation");
        await RejectCreationAsync(customer, [new(s_productId, 1), new(s_productId, 1)], HttpStatusCode.BadRequest, "validation");
        await RejectCreationAsync(customer, [new(Guid.NewGuid(), 1)], HttpStatusCode.UnprocessableEntity, "product.not_found");
        await RejectCreationAsync(customer, [new(s_usdProductId, 1)], HttpStatusCode.UnprocessableEntity, "order.currency_mismatch");
        await RejectCreationAsync(customer, [new(s_scarceProductId, 2)], HttpStatusCode.UnprocessableEntity, "stock.insufficient");
        using var invalidPage = await customer.GetAsync("/orders?pageSize=101", Ct);
        await AssertProblemAsync(invalidPage, HttpStatusCode.BadRequest, "validation");
        using var invalidStatus = await customer.GetAsync("/orders?status=5", Ct);
        await AssertProblemAsync(invalidStatus, HttpStatusCode.BadRequest, "validation");
        using var unrecognized = await customer.GetAsync("/api/v9/orders", Ct);
        await AssertProblemAsync(unrecognized, HttpStatusCode.NotFound);
        using var anonymous = app.CreateClient();
        using var unrecognizedAnonymous = await anonymous.GetAsync("/api/v9/orders", Ct);
        await AssertProblemAsync(unrecognizedAnonymous, HttpStatusCode.NotFound);

        using var openApi = await customer.GetAsync("/openapi/v1.json", Ct);
        await AssertStatusAsync(openApi, HttpStatusCode.OK);
        var document = await JsonAsync(openApi);
        var schemas = document.GetProperty("components").GetProperty("schemas");
        foreach (var name in new[] { "CreateUserRequest", "UpdateUserRequest", "UserResponse" })
        {
            var roles = schemas.GetProperty(name).GetProperty("properties").GetProperty("role").GetProperty("enum");
            roles.EnumerateArray().Select(role => role.GetString()).Order().ShouldBe(["Admin", "Customer"]);
        }
        document.GetProperty("paths").TryGetProperty("/api/v1/orders", out var orders).ShouldBeTrue();
        orders.GetProperty("get").GetProperty("security")[0].TryGetProperty("Bearer", out _).ShouldBeTrue();
        foreach (var route in new[] { "customers", "products", "currencies", "stock" })
        {
            var lookup = document.GetProperty("paths").GetProperty($"/api/v1/{route}").GetProperty("get");
            lookup.GetProperty("security")[0].TryGetProperty("Bearer", out _).ShouldBeTrue();
        }
        document.GetProperty("paths").TryGetProperty("/orders", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task InventoryPersistsReservationsWithoutAnOrder()
    {
        await using var app = await fixture.StartAsync();
        await using var scope = app.Factory.Services.CreateAsyncScope();
        var inventory = scope.ServiceProvider.GetRequiredService<IInventory>();
        StockMovement[] items = [new(s_scarceProductId, 1)];

        (await inventory.ReserveAsync(items, Ct)).ShouldBeNull();
        (await app.ReadStockAsync(s_scarceProductId)).ShouldBe(0);

        (await inventory.ReleaseAsync(items, Ct)).ShouldBeNull();
        (await app.ReadStockAsync(s_scarceProductId)).ShouldBe(1);
    }

    [Fact]
    public async Task OrderSaveFailureRollsBackTheInventoryReservation()
    {
        await using var app = await fixture.StartAsync(new FailOrderUpdate());
        using var admin = await LoginAsync(app, Admin);
        var created = await CreateAsync(admin, s_customerAId, [new(s_scarceProductId, 1)]);
        var id = created.GetProperty("id").GetGuid();

        using var failed = await admin.PostAsync($"/orders/{id}/confirm", null, Ct);
        await AssertStatusAsync(failed, HttpStatusCode.InternalServerError);

        (await app.ReadStockAsync(s_scarceProductId)).ShouldBe(1);
        using var order = await admin.GetAsync($"/orders/{id}", Ct);
        (await JsonAsync(order)).GetProperty("status").GetString().ShouldBe("Placed");
    }

    [Theory]
    [InlineData(1, 1, 0, HttpStatusCode.UnprocessableEntity)]
    [InlineData(5, 3, 2, HttpStatusCode.UnprocessableEntity)]
    [InlineData(7, 3, 1, HttpStatusCode.OK)]
    public async Task DifferentOrdersRecheckAvailableStockAfterAConflict(
        int initialStock, int quantity, int remainingStock, HttpStatusCode otherStatus)
    {
        await using var app = await fixture.StartAsync(new ConcurrentSaves());
        using var admin = await LoginAsync(app, Admin);
        await app.SetStockAsync(s_scarceProductId, initialStock);
        var one = (await CreateAsync(admin, s_customerAId, [new(s_scarceProductId, quantity)])).GetProperty("id").GetGuid();
        var two = (await CreateAsync(admin, s_customerBId, [new(s_scarceProductId, quantity)])).GetProperty("id").GetGuid();

        var responses = await Task.WhenAll(admin.PostAsync($"/orders/{one}/confirm", null, Ct), admin.PostAsync($"/orders/{two}/confirm", null, Ct));
        using var first = responses[0];
        using var second = responses[1];
        responses.Select(response => response.StatusCode).Order().ShouldBe([HttpStatusCode.OK, otherStatus]);
        foreach (var (id, response) in new[] { (one, first), (two, second) })
        {
            if (response.StatusCode == HttpStatusCode.UnprocessableEntity)
                await AssertProblemAsync(response, HttpStatusCode.UnprocessableEntity, "stock.insufficient");

            using var detail = await admin.GetAsync($"/orders/{id}", Ct);
            (await JsonAsync(detail)).GetProperty("status").GetString()
                .ShouldBe(response.IsSuccessStatusCode ? "Confirmed" : "Placed");
        }
        (await app.ReadStockAsync(s_scarceProductId)).ShouldBe(remainingStock);
    }

    [Fact]
    public async Task ParallelConfirmationAndCancellationOfTheSameOrderMoveStockOnce()
    {
        await using (var app = await fixture.StartAsync(new ConcurrentSaves()))
        {
            using var admin = await LoginAsync(app, Admin);
            var id = (await CreateAsync(admin, s_customerAId, [new(s_scarceProductId, 1)])).GetProperty("id").GetGuid();
            await AssertTwoSuccessesAsync(admin, $"/orders/{id}/confirm");
            (await app.ReadStockAsync(s_scarceProductId)).ShouldBe(0);
        }

        var gate = new HoldNextOrderRead();
        await using (var app = await fixture.StartAsync(gate))
        {
            using var admin = await LoginAsync(app, Admin);
            var id = (await CreateAsync(admin, s_customerAId, [new(s_scarceProductId, 1)])).GetProperty("id").GetGuid();
            using var confirmed = await admin.PostAsync($"/orders/{id}/confirm", null, Ct);
            await AssertStatusAsync(confirmed, HttpStatusCode.OK);
            gate.Enable();
            var first = admin.PostAsync($"/orders/{id}/cancel", null, Ct);
            await gate.Ready.WaitAsync(TimeSpan.FromSeconds(10), Ct);
            try
            {
                using var second = await admin.PostAsync($"/orders/{id}/cancel", null, Ct);
                await AssertStatusAsync(second, HttpStatusCode.OK);
            }
            finally
            {
                gate.Release();
            }
            using var response = await first;
            await AssertStatusAsync(response, HttpStatusCode.OK);
            (await app.ReadStockAsync(s_scarceProductId)).ShouldBe(1);
        }
    }

    [Fact]
    public async Task AStaleConfirmationReReadsTheOrderWhenTheOtherCallConsumedAllStock()
    {
        var gate = new HoldNextStockRead();
        await using var app = await fixture.StartAsync(gate);
        using var admin = await LoginAsync(app, Admin);
        var id = (await CreateAsync(admin, s_customerAId, [new(s_scarceProductId, 1)])).GetProperty("id").GetGuid();

        gate.Enable();
        var stale = admin.PostAsync($"/orders/{id}/confirm", null, Ct);
        await gate.Ready.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        try
        {
            using var first = await admin.PostAsync($"/orders/{id}/confirm", null, Ct);
            await AssertStatusAsync(first, HttpStatusCode.OK);
        }
        finally
        {
            gate.Release();
        }

        using var second = await stale;
        await AssertStatusAsync(second, HttpStatusCode.OK);
        (await app.ReadStockAsync(s_scarceProductId)).ShouldBe(0);
    }

    [Fact]
    public async Task AStaleCancellationSucceedsWhenTheOtherCallFilledStockToCapacity()
    {
        var gate = new HoldNextStockRead();
        await using var app = await fixture.StartAsync(gate);
        using var admin = await LoginAsync(app, Admin);
        var id = (await CreateAsync(admin, s_customerAId, [new(s_scarceProductId, 1)])).GetProperty("id").GetGuid();
        using var confirmed = await admin.PostAsync($"/orders/{id}/confirm", null, Ct);
        await AssertStatusAsync(confirmed, HttpStatusCode.OK);
        await app.SetStockAsync(s_scarceProductId, int.MaxValue - 1);

        gate.Enable();
        var stale = admin.PostAsync($"/orders/{id}/cancel", null, Ct);
        await gate.Ready.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        try
        {
            using var winner = await admin.PostAsync($"/orders/{id}/cancel", null, Ct);
            await AssertStatusAsync(winner, HttpStatusCode.OK);
        }
        finally
        {
            gate.Release();
        }

        using var response = await stale;
        await AssertStatusAsync(response, HttpStatusCode.OK);
        (await app.ReadStockAsync(s_scarceProductId)).ShouldBe(int.MaxValue);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AConfirmationRacingACancellationPreservesInventory(bool confirmWins)
    {
        var gate = new HoldNextOrderRead();
        await using var app = await fixture.StartAsync(gate);
        using var admin = await LoginAsync(app, Admin);
        var id = (await CreateAsync(admin, s_customerAId, [new(s_scarceProductId, 1)])).GetProperty("id").GetGuid();
        gate.Enable();
        var pending = admin.PostAsync($"/orders/{id}/{(confirmWins ? "cancel" : "confirm")}", null, Ct);
        await gate.Ready.WaitAsync(TimeSpan.FromSeconds(10), Ct);
        try
        {
            using var first = await admin.PostAsync($"/orders/{id}/{(confirmWins ? "confirm" : "cancel")}", null, Ct);
            await AssertStatusAsync(first, HttpStatusCode.OK);
        }
        finally
        {
            gate.Release();
        }

        using var second = await pending;
        await AssertStatusAsync(second, confirmWins ? HttpStatusCode.OK : HttpStatusCode.Conflict);
        (await app.ReadStockAsync(s_scarceProductId)).ShouldBe(1);
        using var order = await admin.GetAsync($"/orders/{id}", Ct);
        (await JsonAsync(order)).GetProperty("status").GetString().ShouldBe("Canceled");
    }

    [Fact]
    public async Task FailingOneStockLineRollsBackTheWholeConfirmation()
    {
        await using var app = await fixture.StartAsync();
        using var admin = await LoginAsync(app, Admin);
        var twoLines = (await CreateAsync(admin, s_customerAId, [new(s_productId, 2), new(s_scarceProductId, 1)])).GetProperty("id").GetGuid();
        var winner = (await CreateAsync(admin, s_customerBId, [new(s_scarceProductId, 1)])).GetProperty("id").GetGuid();
        using var consumed = await admin.PostAsync($"/orders/{winner}/confirm", null, Ct);
        await AssertStatusAsync(consumed, HttpStatusCode.OK);
        using var failed = await admin.PostAsync($"/orders/{twoLines}/confirm", null, Ct);
        await AssertProblemAsync(failed, HttpStatusCode.UnprocessableEntity, "stock.insufficient");
        (await app.ReadStockAsync(s_productId)).ShouldBe(100);
        using var placed = await admin.GetAsync($"/orders/{twoLines}", Ct);
        (await JsonAsync(placed)).GetProperty("status").GetString().ShouldBe("Placed");
    }

    [Theory]
    [InlineData("auth", "AuthPermitLimit")]
    [InlineData("write", "WritePermitLimit")]
    [InlineData("read", "ReadBurst")]
    [InlineData("global", "GlobalPermitLimit")]
    public async Task RateLimitResponsesIncludeRetryAfter(string policy, string limitKey)
    {
        await using var app = await fixture.StartAsync(settings: new Dictionary<string, string> { [$"RateLimiting:{limitKey}"] = "1" });
        using var client = policy == "auth"
            ? app.CreateClient()
            : await LoginAsync(app, CustomerA);

        if (policy != "global")
        {
            using var first = await RateRequestAsync(client, policy);
            first.IsSuccessStatusCode.ShouldBeTrue(await first.Content.ReadAsStringAsync(Ct));
        }
        using var blocked = await RateRequestAsync(client, policy);
        await AssertProblemAsync(blocked, HttpStatusCode.TooManyRequests, "rate_limit.exceeded");
        blocked.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeGreaterThan(0);
    }

    private static Task<HttpResponseMessage> RateRequestAsync(HttpClient client, string policy) => policy switch
    {
        "auth" => client.PostAsJsonAsync("/auth/token", CustomerA, Ct),
        "write" => PostOrderAsync(client, s_customerAId, [new(s_productId, 1)]),
        _ => client.GetAsync("/orders", Ct)
    };

    private static async Task<JsonElement> CreateAsync(HttpClient client, Guid customer, Line[] items)
    {
        using var response = await PostOrderAsync(client, customer, items);
        await AssertStatusAsync(response, HttpStatusCode.Created);
        var order = await JsonAsync(response);
        response.Headers.Location!.ToString().ShouldBe($"/orders/{order.GetProperty("id").GetGuid()}");
        return order;
    }

    private static async Task RejectCreationAsync(HttpClient client, Line[] items, HttpStatusCode status, string code)
    {
        using var response = await PostOrderAsync(client, s_customerAId, items);
        await AssertProblemAsync(response, status, code);
    }

    private static Task<HttpResponseMessage> PostOrderAsync(HttpClient client, Guid customer, Line[] items) =>
        client.PostAsJsonAsync("/orders", new { customerId = customer, currency = "BRL", items }, Ct);

    private static async Task AssertTwoSuccessesAsync(HttpClient client, string url)
    {
        var responses = await Task.WhenAll(client.PostAsync(url, null, Ct), client.PostAsync(url, null, Ct));
        using var first = responses[0];
        using var second = responses[1];
        await AssertStatusAsync(first, HttpStatusCode.OK);
        await AssertStatusAsync(second, HttpStatusCode.OK);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string? code = null)
    {
        await AssertStatusAsync(response, status);
        var json = await JsonAsync(response);
        json.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
        if (code is not null)
            json.GetProperty("code").GetString().ShouldBe(code);
    }

    private sealed record Line(Guid ProductId, int Quantity);
}
