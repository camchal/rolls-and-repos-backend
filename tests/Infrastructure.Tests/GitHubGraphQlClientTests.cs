using System.Net;
using Application.Ports;
using Infrastructure.GitHub;
using Microsoft.Extensions.Options;

namespace Infrastructure.Tests;

/// <summary>
/// BE-7 / SEC-T-6 / SEC-T-13 — the GraphQL client adapter (FR-001/002/005/006,
/// DR-001/002/003, NFR-002, SEC-001/006/011/014). Control-flow outcomes are never
/// thrown; the client only ever POSTs to the constant GitHub host; the token and
/// User-Agent are sent; and over-deep, over-sized, or errored payloads fail safe.
/// </summary>
public sealed class GitHubGraphQlClientTests
{
    private const string ValidUserJson =
        """
        {"data":{"repositoryOwner":{"__typename":"User","login":"octocat","databaseId":583231,
        "avatarUrl":"https://avatars/octocat.png","createdAt":"2011-01-25T18:44:36Z",
        "followers":{"totalCount":120},
        "contributionsCollection":{"totalPullRequestContributions":40,
        "totalPullRequestReviewContributions":30,"totalIssueContributions":20,
        "contributionCalendar":{"totalContributions":1234,
        "weeks":[{"contributionDays":[{"date":"2024-01-01","contributionCount":1}]}]}},
        "repositories":{"nodes":[{"stargazerCount":100,"primaryLanguage":{"name":"C#"}}]}}}}
        """;

    private static GitHubGraphQlClient Client(
        StubHttpMessageHandler handler, GitHubOptions? options = null) =>
        new(
            new HttpClient(handler),
            TimeProvider.System,
            Options.Create(options ?? new GitHubOptions { Token = "test-token", UserAgent = "rolls-and-repos" }));

    [Fact]
    [Trait("task", "BE-7")]
    public async Task Valid_user_response_maps_to_a_found_snapshot()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, ValidUserJson);

        var outcome = await Client(handler).FetchAsync("octocat");

        var found = Assert.IsType<ProfileFetchOutcome.Found>(outcome);
        Assert.Equal(GitHubAccountType.User, found.Profile.AccountType);
        Assert.Equal(583231, found.Profile.Snapshot.AccountId);
        Assert.Equal(120, found.Profile.Snapshot.Followers);
    }

    [Fact]
    [Trait("task", "BE-7")]
    [Trait("task", "NFR-002")]
    public async Task Sends_the_service_token_and_user_agent()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, ValidUserJson);

        await Client(handler, new GitHubOptions { Token = "secret-token", UserAgent = "rolls-and-repos" })
            .FetchAsync("octocat");

        var request = Assert.Single(handler.Requests);
        Assert.Equal("Bearer secret-token", Assert.Single(request.Headers.GetValues("Authorization")));
        Assert.Contains("rolls-and-repos", request.Headers.UserAgent.ToString());
    }

    [Theory]
    [Trait("task", "BE-7")]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData((HttpStatusCode)429)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Non_success_status_maps_to_unavailable_never_throws(HttpStatusCode status)
    {
        var outcome = await Client(new StubHttpMessageHandler(status, "{}")).FetchAsync("octocat");

        Assert.IsType<ProfileFetchOutcome.Unavailable>(outcome);
    }

    [Fact]
    [Trait("task", "BE-7")]
    public async Task Transport_failure_maps_to_unavailable_never_throws()
    {
        var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException("connection reset"));

        Assert.IsType<ProfileFetchOutcome.Unavailable>(await Client(handler).FetchAsync("octocat"));
    }

    [Fact]
    [Trait("task", "BE-7")]
    public async Task Missing_login_resolves_to_not_found()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, """{"data":{"repositoryOwner":null}}""");

        Assert.IsType<ProfileFetchOutcome.NotFound>(await Client(handler).FetchAsync("ghost"));
    }

    [Fact]
    [Trait("task", "SEC-T-13")]
    public async Task Only_ever_posts_to_the_constant_github_graphql_host()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, ValidUserJson);

        await Client(handler).FetchAsync("octocat");

        // Exactly one outbound call — the POST. Avatars and other URLs are never fetched.
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("api.github.com", request.RequestUri!.Host);
        Assert.Equal(Uri.UriSchemeHttps, request.RequestUri!.Scheme);
        Assert.Equal("https://api.github.com/graphql", request.RequestUri!.ToString());
    }

    [Fact]
    [Trait("task", "SEC-T-6")]
    public async Task Graphql_errors_map_to_unavailable()
    {
        var body = """{"errors":[{"message":"API rate limit exceeded","type":"RATE_LIMITED"}],"data":null}""";

        Assert.IsType<ProfileFetchOutcome.Unavailable>(
            await Client(new StubHttpMessageHandler(HttpStatusCode.OK, body)).FetchAsync("octocat"));
    }

    [Fact]
    [Trait("task", "SEC-T-6")]
    public async Task Over_deep_payload_is_rejected_by_bounded_maxdepth()
    {
        var deep = string.Concat(Enumerable.Repeat("""{"a":""", 40)) + "1" + new string('}', 40);

        Assert.IsType<ProfileFetchOutcome.Unavailable>(
            await Client(new StubHttpMessageHandler(HttpStatusCode.OK, deep)).FetchAsync("octocat"));
    }

    [Fact]
    [Trait("task", "SEC-T-6")]
    public async Task Over_sized_payload_is_capped_to_unavailable()
    {
        var huge = "{\"data\":{\"padding\":\"" + new string('a', 3 * 1024 * 1024) + "\"}}";

        Assert.IsType<ProfileFetchOutcome.Unavailable>(
            await Client(new StubHttpMessageHandler(HttpStatusCode.OK, huge)).FetchAsync("octocat"));
    }
}
