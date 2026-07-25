using Application.Ports;

namespace Api.Tests;

/// <summary>
/// BE-16 / SEC-T-1 / SEC-010 - request logging is minimal by design and never leaks
/// the subject. Normal outcomes (200/404) are NOT logged per request - Cloud Run's
/// built-in request/status/latency metrics cover them, and per-request logs are the
/// SEC-003 log-amplification vector under a bot flood. The one request-driven log is a
/// throttled Warning when a lookup degrades to 503; across every path the login never
/// appears in cleartext and neither the token nor an Authorization header is logged
/// (NFR-012, SEC-010, SEC-002).
/// </summary>
public sealed class LoggingTests
{
    private const string DistinctiveLogin = "zzsecretloguserzz";
    private const string Token = "super-secret-token-value";

    private static async Task<CapturingLoggerProvider> RunAsync(ProfileFetchOutcome outcome, string username)
    {
        var capture = new CapturingLoggerProvider();
        var provider = new FakeGitHubProfileProvider(outcome);
        using var factory = new CharacterApiFactory(provider, token: Token, loggerProvider: capture);
        using var client = factory.CreateClient();

        await client.GetAsync($"/api/character/{username}");
        return capture;
    }

    [Fact]
    [Trait("task", "SEC-T-1")]
    [Trait("task", "SEC-010")]
    public async Task The_degraded_path_logs_a_throttled_warning_without_pii()
    {
        var capture = await RunAsync(Outcomes.Unavailable, DistinctiveLogin);

        // The 503 path emits exactly the degraded-state Warning (BE-16)...
        Assert.Contains(capture.Entries, e =>
            e.Contains("Warning", StringComparison.Ordinal)
            && e.Contains("Serving 503", StringComparison.Ordinal));

        // ...and no log on any path carries the login, the token, or an auth header (SEC-010).
        foreach (var entry in capture.Entries)
        {
            Assert.DoesNotContain(DistinctiveLogin, entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Token, entry, StringComparison.Ordinal);
            Assert.DoesNotContain("Bearer", entry, StringComparison.Ordinal);
        }
    }

    [Theory]
    [Trait("task", "BE-16")]
    [InlineData("found")]
    [InlineData("notfound")]
    public async Task A_served_or_missing_request_is_not_logged_per_request(string path)
    {
        ProfileFetchOutcome outcome = path == "found"
            ? Outcomes.User(1, DistinctiveLogin)
            : Outcomes.NotFound;

        var capture = await RunAsync(outcome, DistinctiveLogin);

        // No per-request operational line - normal traffic is covered by Cloud Run metrics.
        Assert.DoesNotContain(capture.Entries, e =>
            e.Contains("Character request", StringComparison.Ordinal));
        Assert.DoesNotContain(capture.Entries, e =>
            e.Contains("Serving 503", StringComparison.Ordinal));
        // And certainly never the login in cleartext.
        Assert.All(capture.Entries, e =>
            Assert.DoesNotContain(DistinctiveLogin, e, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("task", "SEC-T-1")]
    public async Task An_invalid_username_is_not_logged_in_cleartext_either()
    {
        // An invalid username is rejected at the edge (400); it must not be echoed to logs.
        var capture = await RunAsync(Outcomes.NotFound, DistinctiveLogin + "!!");

        Assert.All(capture.Entries, entry =>
            Assert.DoesNotContain(DistinctiveLogin, entry, StringComparison.OrdinalIgnoreCase));
    }
}
