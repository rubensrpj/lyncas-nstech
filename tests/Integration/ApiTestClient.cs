using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Shouldly;

namespace Nstech.Integration.Tests;

internal sealed record DemoCredentials(string Username, string Password);

internal static class ApiTestClient
{
    internal static readonly DemoCredentials Admin = new("admin", "administrador123");
    internal static readonly DemoCredentials CustomerA = new("cliente.a", "OrderDemo-ClienteA!2026");
    internal static CancellationToken Ct => TestContext.Current.CancellationToken;

    internal static async Task<HttpClient> LoginAsync(TestApplication app, DemoCredentials credentials, string path = "/auth/token")
    {
        var client = app.CreateClient();
        using var response = await client.PostAsJsonAsync(path, credentials, Ct);
        await AssertStatusAsync(response, HttpStatusCode.OK);
        var token = (await JsonAsync(response)).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    internal static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode status) =>
        response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync(Ct));

    internal static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync(Ct));
}
