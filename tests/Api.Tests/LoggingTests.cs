using Application.Ports;

namespace Api.Tests;

/// <summary>
/// BE-16 / SEC-T-1 - request logging carries operational fields only. Across every
/// outcome path the login never appears in cleartext (it is keyed by a hash), and
/// neither the service token nor an Authorization header is ever logged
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

    [Theory]
    [Trait("task", "SEC-T-1")]
    [Trait("task", "SEC-010")]
    [InlineData("found")]
    [InlineData("notfound")]
    [InlineData("unavailable")]
    public async Task No_path_logs_the_login_or_the_token(string path)
    {
        ProfileFetchOutcome outcome = path switch
        {
            "found" => Outcomes.User(1, DistinctiveLogin),
            "notfound" => Outcomes.NotFound,
            _ => Outcomes.Unavailable,
        };

        var capture = await RunAsync(outcome, DistinctiveLogin);

        Assert.NotEmpty(capture.Entries); // logging actually happened (BE-16)
        foreach (var entry in capture.Entries)
        {
            Assert.DoesNotContain(DistinctiveLogin, entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Token, entry, StringComparison.Ordinal);
            Assert.DoesNotContain("Bearer", entry, StringComparison.Ordinal);
        }
    }

    [Fact]
    [Trait("task", "SEC-T-1")]
    public async Task An_invalid_username_is_not_logged_in_cleartext_either()
    {
        // An invalid username is rejected at the edge; it must not be echoed to logs.
        var capture = await RunAsync(Outcomes.NotFound, DistinctiveLogin + "!!");

        Assert.All(capture.Entries, entry =>
            Assert.DoesNotContain(DistinctiveLogin, entry, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    [Trait("task", "BE-16")]
    public async Task The_operational_log_records_the_outcome_and_status()
    {
        var capture = await RunAsync(Outcomes.User(1, DistinctiveLogin), DistinctiveLogin);

        Assert.Contains(capture.Entries, e =>
            e.Contains("Character request", StringComparison.Ordinal)
            && e.Contains("Success", StringComparison.Ordinal)
            && e.Contains("200", StringComparison.Ordinal));
    }
}
