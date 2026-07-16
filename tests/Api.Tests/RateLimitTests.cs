using System.Net;

namespace Api.Tests;

/// <summary>
/// BE-14 / SEC-T-4 / SEC-T-5 — the per-IP limiter (ADR-0007, SEC-003) rejects a
/// single source with 429 past its window, and a spoofed <c>X-Forwarded-For</c>
/// cannot mint fresh per-IP buckets because no proxy is trusted (SEC-004): rotating
/// the header does not evade the limit. (The global outbound-budget ceiling that
/// IP-rotation also cannot beat is unit-tested in <c>GitHubBudgetTests</c>.)
/// </summary>
public sealed class RateLimitTests
{
    private static readonly Dictionary<string, string?> TwoPerWindow = new()
    {
        ["RateLimit:PermitPerWindow"] = "2",
        ["RateLimit:Window"] = "00:05:00", // long enough that the burst is one window
        ["RateLimit:QueueLimit"] = "0",
    };

    [Fact]
    [Trait("task", "BE-14")]
    [Trait("task", "SEC-T-4")]
    public async Task A_single_ip_is_limited_past_its_window()
    {
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1));
        using var factory = new CharacterApiFactory(provider, settings: TwoPerWindow);
        using var client = factory.CreateClient();

        var first = await client.GetAsync("/api/character/octocat");
        var second = await client.GetAsync("/api/character/octocat");
        var third = await client.GetAsync("/api/character/octocat");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    [Fact]
    [Trait("task", "SEC-T-5")]
    public async Task A_spoofed_forwarded_for_cannot_mint_fresh_buckets()
    {
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1));
        using var factory = new CharacterApiFactory(provider, settings: TwoPerWindow);
        using var client = factory.CreateClient();

        // Each request claims a different client IP via X-Forwarded-For. With no trusted
        // proxy, the header is ignored and they all share the real connection's bucket —
        // so the third is still limited. (Were the header honoured, each would get its
        // own bucket and none would be limited.)
        var first = await SendWithForwardedFor(client, "203.0.113.1");
        var second = await SendWithForwardedFor(client, "203.0.113.2");
        var third = await SendWithForwardedFor(client, "203.0.113.3");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendWithForwardedFor(HttpClient client, string ip)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/character/octocat");
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        return await client.SendAsync(request);
    }
}
