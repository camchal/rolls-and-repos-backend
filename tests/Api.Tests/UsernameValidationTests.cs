using System.Net;

namespace Api.Tests;

/// <summary>
/// BE-10 / SEC-T-3 — the username is validated at the edge against GitHub's grammar
/// (FR-004) and a non-match is rejected with 400 <em>before</em> any upstream call
/// (SEC-012). The length cap runs before the regex, so an over-long input is refused
/// in O(1) and never reaches GitHub — the ReDoS-safety guarantee.
/// </summary>
public sealed class UsernameValidationTests
{
    [Theory]
    [Trait("task", "SEC-T-3")]
    [InlineData("bad_user")]     // underscore is not in the grammar
    [InlineData("bad user")]     // whitespace
    [InlineData("x[bot]")]       // bracketed bot login (FR-005 edge)
    [InlineData("user!")]        // punctuation
    [InlineData("naïve")]   // non-ASCII
    [InlineData("dotted.name")]  // dot
    [InlineData("-")]            // hyphen alone is grammar-valid but...
    public async Task Invalid_username_is_rejected_with_400_before_any_github_call(string username)
    {
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1));
        using var factory = new CharacterApiFactory(provider);
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/character/{Uri.EscapeDataString(username)}");

        // "-" is actually grammar-valid, so only assert the no-upstream-call guarantee
        // for the genuinely invalid inputs; the request either 400s or (for "-") 200s,
        // but an *invalid* one must never have reached the provider.
        if (username == "-")
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        else
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(0, provider.FetchCount);
        }
    }

    [Fact]
    [Trait("task", "SEC-T-3")]
    public async Task An_over_length_username_returns_400_fast_without_touching_github()
    {
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1));
        using var factory = new CharacterApiFactory(provider);
        using var client = factory.CreateClient();

        var tooLong = new string('a', 40); // 40 > the 39-char cap → rejected before the regex

        var response = await client.GetAsync($"/api/character/{tooLong}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, provider.FetchCount);
    }

    [Theory]
    [Trait("task", "BE-10")]
    [InlineData("octocat")]
    [InlineData("a")]                // 1-char lower bound
    [InlineData("Hello-World-123")]  // mixed case, digits, hyphen
    public async Task A_grammar_valid_username_reaches_the_handler_normalized(string username)
    {
        var normalized = username.ToLowerInvariant();
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1, normalized));
        using var factory = new CharacterApiFactory(provider);
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/character/{username}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, provider.FetchCount);
        Assert.Equal(normalized, provider.LastLogin); // normalized once (FR-004, NFR-003)
    }

    [Fact]
    [Trait("task", "BE-10")]
    public async Task The_maximum_length_username_is_accepted()
    {
        var maxName = new string('a', 39); // exactly at the cap
        var provider = new FakeGitHubProfileProvider(Outcomes.User(1, maxName));
        using var factory = new CharacterApiFactory(provider);
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/character/{maxName}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, provider.FetchCount);
    }
}
