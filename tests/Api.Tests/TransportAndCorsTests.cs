using System.Net;

namespace Api.Tests;

/// <summary>
/// BE-15 / SEC-T-8 - transport and CORS hardening (NFR-011, SEC-008/009). In
/// production HTTP is redirected to HTTPS and HSTS is emitted; CORS reflects only an
/// allow-listed origin and never enables credentials.
/// </summary>
public sealed class TransportAndCorsTests
{
    private const string AllowedOrigin = "https://app.example";

    private static readonly Dictionary<string, string?> CorsAllowlist = new()
    {
        ["Cors:AllowedOrigins:0"] = AllowedOrigin,
    };

    [Fact]
    [Trait("task", "SEC-T-8")]
    [Trait("task", "SEC-008")]
    public async Task Production_redirects_http_to_https()
    {
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1));
        using var factory = new CharacterApiFactory(provider, environment: "Production");
        factory.ClientOptions.AllowAutoRedirect = false;
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/character/octocat");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode); // 307
        Assert.Equal(Uri.UriSchemeHttps, response.Headers.Location?.Scheme);
    }

    [Fact]
    [Trait("task", "SEC-T-8")]
    [Trait("task", "SEC-008")]
    public async Task Production_emits_an_hsts_header_over_https()
    {
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1));
        using var factory = new CharacterApiFactory(provider, environment: "Production");
        // A non-localhost host: UseHsts excludes localhost by default.
        factory.ClientOptions.BaseAddress = new Uri("https://rollsandrepos.test");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/character/octocat");

        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    [Trait("task", "SEC-T-8")]
    [Trait("task", "SEC-009")]
    public async Task An_allowlisted_origin_is_reflected_without_credentials()
    {
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1));
        using var factory = new CharacterApiFactory(provider, settings: CorsAllowlist);
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/character/octocat");
        request.Headers.Add("Origin", AllowedOrigin);
        var response = await client.SendAsync(request);

        Assert.Equal(AllowedOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [Fact]
    [Trait("task", "SEC-T-8")]
    [Trait("task", "SEC-009")]
    public async Task A_non_allowlisted_origin_gets_no_cors_grant()
    {
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1));
        using var factory = new CharacterApiFactory(provider, settings: CorsAllowlist);
        using var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/character/octocat");
        request.Headers.Add("Origin", "https://evil.example");
        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
