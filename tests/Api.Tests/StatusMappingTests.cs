using System.Net;
using System.Text.Json;
using Application.Ports;
using Microsoft.Extensions.Hosting;

namespace Api.Tests;

/// <summary>
/// BE-11 / QA-8 — the Api is the only layer that maps the closed
/// <see cref="Application.GenerateResult"/> union to HTTP (ADR-0004): Success→200,
/// NotFound/NotAPerson→404, Unavailable→503, and any unexpected fault→a generic 500
/// that leaks nothing (SEC-007). Error bodies are RFC-7807 ProblemDetails.
/// (The dependency-rule tests prove no other layer references HTTP.)
/// </summary>
public sealed class StatusMappingTests
{
    private static async Task<HttpResponseMessage> GetAsync(
        ProfileFetchOutcome outcome, string username = "octocat")
    {
        var provider = new FakeGitHubProfileProvider(outcome);
        using var factory = new CharacterApiFactory(provider);
        using var client = factory.CreateClient();
        return await client.GetAsync($"/api/character/{username}");
    }

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    [Fact]
    [Trait("task", "BE-11")]
    public async Task A_derived_sheet_is_returned_as_200_with_the_dto()
    {
        var response = await GetAsync(Outcomes.User(583231, "octocat"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = await BodyAsync(response);
        Assert.Equal(583231, root.GetProperty("accountId").GetInt64());
        Assert.Equal("octocat", root.GetProperty("login").GetString());
        Assert.Equal(6, root.GetProperty("abilities").GetArrayLength());
        // ADR-0011: the wire carries only a numeric tierIndex, never a tier name/color.
        Assert.True(root.GetProperty("abilities")[0].TryGetProperty("tierIndex", out _));
    }

    [Fact]
    [Trait("task", "BE-11")]
    public async Task An_unknown_user_maps_to_a_404_problem()
    {
        var response = await GetAsync(Outcomes.NotFound);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var root = await BodyAsync(response);
        Assert.Equal("No such user", root.GetProperty("title").GetString());
    }

    [Fact]
    [Trait("task", "BE-11")]
    public async Task An_organization_maps_to_a_personal_profiles_only_404()
    {
        var response = await GetAsync(Outcomes.Organization(42, "github"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var root = await BodyAsync(response);
        Assert.Equal("Personal profiles only", root.GetProperty("title").GetString());
    }

    [Fact]
    [Trait("task", "BE-11")]
    public async Task An_unavailable_upstream_maps_to_a_503_problem()
    {
        var response = await GetAsync(Outcomes.Unavailable);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var root = await BodyAsync(response);
        Assert.Equal(503, root.GetProperty("status").GetInt32());
    }

    [Fact]
    [Trait("task", "QA-8")]
    [Trait("task", "SEC-007")]
    public async Task An_unexpected_fault_is_a_generic_500_that_leaks_nothing()
    {
        const string secret = "boom-a4f3-internal-detail";
        var provider = new FakeGitHubProfileProvider(_ => throw new InvalidOperationException(secret));
        using var factory = new CharacterApiFactory(provider, environment: Environments.Production);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/character/octocat");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain(secret, body, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);
        Assert.DoesNotContain("StackTrace", body, StringComparison.OrdinalIgnoreCase);
    }
}
