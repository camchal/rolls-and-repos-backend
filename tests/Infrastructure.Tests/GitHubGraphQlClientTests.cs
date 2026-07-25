using System.Net;
using System.Text;
using Application.Ports;
using Infrastructure.GitHub;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Infrastructure.Tests;

/// <summary>
/// BE-7 / SEC-T-6 / SEC-T-13 - the GraphQL client adapter (FR-001/002/005/006,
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

    // A whole-query resource-limit rejection (HTTP 200, null data) - the DR-005 trigger.
    private const string ResourceLimitJson =
        """{"data":null,"errors":[{"message":"Resource limits for this query exceeded.","type":"RESOURCE_LIMITS_EXCEEDED"}]}""";

    // A valid REDUCED-query response: calendar total only, no engagement totals or weeks.
    private const string ReducedUserJson =
        """
        {"data":{"repositoryOwner":{"__typename":"User","login":"bagder","databaseId":772,
        "avatarUrl":"https://avatars/bagder.png","createdAt":"2009-01-01T00:00:00Z",
        "followers":{"totalCount":9000},
        "contributionsCollection":{"contributionCalendar":{"totalContributions":5000}},
        "repositories":{"nodes":[{"stargazerCount":30000,"primaryLanguage":{"name":"C"}}]}}}}
        """;

    private static GitHubGraphQlClient Client(
        StubHttpMessageHandler handler, GitHubOptions? options = null, GitHubBudget? budget = null) =>
        new(
            new HttpClient(handler),
            TimeProvider.System,
            Options.Create(options ?? new GitHubOptions { Token = "test-token", UserAgent = "rolls-and-repos" }),
            budget ?? UnspentBudget(),
            NullLogger<GitHubGraphQlClient>.Instance);

    private static GitHubBudget UnspentBudget() =>
        new(new TestTimeProvider(DateTimeOffset.UnixEpoch),
            Options.Create(new GitHubBudgetOptions { Limit = 100, Window = TimeSpan.FromHours(1) }));

    /// <summary>A stub that returns the given bodies in order (repeating the last), each HTTP 200.</summary>
    private static StubHttpMessageHandler Sequence(params string[] bodies)
    {
        var index = 0;
        return new StubHttpMessageHandler(_ =>
        {
            var body = bodies[Math.Min(index, bodies.Length - 1)];
            index++;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
        });
    }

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

        // Exactly one outbound call - the POST. Avatars and other URLs are never fetched.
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

    [Fact]
    [Trait("task", "DR-005")]
    public async Task Resource_limit_falls_back_to_the_reduced_query_and_flags_engagement_unmeasurable()
    {
        var handler = Sequence(ResourceLimitJson, ReducedUserJson);

        var found = Assert.IsType<ProfileFetchOutcome.Found>(await Client(handler).FetchAsync("bagder"));

        var snapshot = found.Profile.Snapshot;
        Assert.True(snapshot.EngagementUnmeasurable);
        Assert.Null(snapshot.PullRequests);         // engagement detail was not requested…
        Assert.Null(snapshot.ReviewsAndIssues);
        Assert.Null(snapshot.LongestStreakDays);
        Assert.Equal(5000, snapshot.ContributionsLastYear); // …but the cheap metrics are still exact
        Assert.Equal(30000, snapshot.StarsTop100);
        Assert.Equal(9000, snapshot.Followers);
        Assert.Equal(2, handler.Requests.Count);     // primary + exactly one reduced fallback
    }

    [Fact]
    [Trait("task", "SEC-T-6")]
    public async Task Reduced_fallback_that_still_errors_is_unavailable_and_never_falls_back_again()
    {
        // Primary AND reduced both hit the resource limit; a third body is offered but must
        // never be requested - the fallback is terminal (no infinite loop).
        var handler = Sequence(ResourceLimitJson, ResourceLimitJson, ValidUserJson);

        Assert.IsType<ProfileFetchOutcome.Unavailable>(await Client(handler).FetchAsync("bagder"));
        Assert.Equal(2, handler.Requests.Count);     // primary + one reduced, then stop
    }

    [Fact]
    [Trait("task", "SEC-003")]
    public async Task Fallback_consumes_a_budget_slot_and_degrades_when_the_budget_is_spent()
    {
        var handler = Sequence(ResourceLimitJson, ReducedUserJson);
        // A one-token bucket, drained: the fallback finds no slot left. The static test
        // clock never advances, so no token refills back in.
        var spent = new GitHubBudget(
            new TestTimeProvider(DateTimeOffset.UnixEpoch),
            Options.Create(new GitHubBudgetOptions { Limit = 1, BurstCapacity = 1, Window = TimeSpan.FromHours(1) }));
        spent.TryAcquire();

        Assert.IsType<ProfileFetchOutcome.Unavailable>(await Client(handler, budget: spent).FetchAsync("bagder"));
        Assert.Single(handler.Requests);            // primary only - the fallback was refused a budget slot
    }
}
