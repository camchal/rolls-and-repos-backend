using System.Net;
using System.Text.Json;

namespace Api.Tests;

/// <summary>
/// BE-17 / SEC-T-7 — a liveness probe is always available, and the OpenAPI document
/// is served outside Production but returns 404 in Production so the schema is not
/// exposed there (SEC-026). (The production no-leak 500 is covered by
/// <c>StatusMappingTests</c>.)
/// </summary>
public sealed class OpenApiAndHealthTests
{
    private static CharacterApiFactory Factory(string environment) =>
        new(new FakeGitHubProfileProvider(Outcomes.User(1)), environment: environment);

    [Fact]
    [Trait("task", "BE-17")]
    public async Task Health_returns_200()
    {
        using var factory = Factory("Production");
        factory.ClientOptions.BaseAddress = new Uri("https://localhost"); // avoid the prod https redirect
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("task", "BE-17")]
    public async Task Version_returns_a_semver_version_json()
    {
        using var factory = Factory("Production");
        factory.ClientOptions.BaseAddress = new Uri("https://localhost"); // avoid the prod https redirect
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/version");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var version = doc.RootElement.GetProperty("version").GetString();
        Assert.Matches(@"^\d+\.\d+\.\d+$", version!); // shape, not the literal — a bump stays green
    }

    [Fact]
    [Trait("task", "BE-17")]
    public async Task The_openapi_document_is_available_outside_production()
    {
        using var factory = Factory("Development");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("openapi", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("task", "SEC-T-7")]
    [Trait("task", "SEC-026")]
    public async Task The_openapi_document_is_404_in_production()
    {
        using var factory = Factory("Production");
        factory.ClientOptions.BaseAddress = new Uri("https://localhost"); // reach the app, not the redirect
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
