using Application.Ports;
using Infrastructure.GitHub;

namespace Infrastructure.Tests;

/// <summary>
/// BE-6 - response → <see cref="Domain.ProfileSnapshot"/> mapping (DR-002/003/004,
/// ADR-0006, FR-005). Verifies the pre-computed time-derived quantities (age,
/// streak), the top-100 star sum, distinct-language count, engagement split, and the
/// account-type / not-found / errors outcomes. Time enters only as an explicit
/// <c>now</c>, keeping the mapping deterministic and the Domain clock-free.
/// </summary>
public sealed class GitHubResponseMapperTests
{
    private static readonly DateTimeOffset Now = new(2024, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private static GraphQlContributionWeek Week(params int[] counts) =>
        new([.. counts.Select((count, i) => new GraphQlContributionDay($"2024-01-{i + 1:D2}", count))]);

    [Fact]
    [Trait("task", "BE-6")]
    public void A_user_response_maps_every_metric()
    {
        var owner = new GraphQlRepositoryOwner(
            TypeName: "User",
            Login: "octocat",
            DatabaseId: 583231,
            AvatarUrl: "https://avatars/octocat.png",
            Bio: "Building the internet, one commit at a time.",
            CreatedAt: Now.AddDays(-500),
            Followers: new GraphQlFollowers(120),
            ContributionsCollection: new GraphQlContributions(
                TotalPullRequestContributions: 40,
                TotalPullRequestReviewContributions: 30,
                TotalIssueContributions: 20,
                ContributionCalendar: new GraphQlContributionCalendar(
                    TotalContributions: 1234,
                    // Two weeks flattened: a run of 3, break, then a cross-week run of 4.
                    Weeks: [Week(0, 1, 1, 1, 0, 1, 1), Week(1, 1, 0, 0, 0, 0, 0)])),
            Repositories: new GraphQlRepositoryConnection(
            [
                new GraphQlRepository(100, new GraphQlPrimaryLanguage("C#")),
                new GraphQlRepository(50, new GraphQlPrimaryLanguage("Go")),
                new GraphQlRepository(10, new GraphQlPrimaryLanguage("C#")),
                new GraphQlRepository(5, null),
            ]));

        var outcome = GitHubResponseMapper.Map(new GraphQlResponse(new GraphQlData(owner), null), Now);

        var found = Assert.IsType<ProfileFetchOutcome.Found>(outcome);
        Assert.Equal(GitHubAccountType.User, found.Profile.AccountType);
        Assert.Equal("octocat", found.Profile.Login);
        Assert.Equal("https://avatars/octocat.png", found.Profile.AvatarUrl);
        Assert.Equal("Building the internet, one commit at a time.", found.Profile.Bio);

        var snapshot = found.Profile.Snapshot;
        Assert.Equal(583231, snapshot.AccountId);
        Assert.Equal(1234, snapshot.ContributionsLastYear);
        Assert.Equal(500, snapshot.AccountAgeDays);
        Assert.Equal(4, snapshot.LongestStreakDays);   // 1,1,0,1,1,1,1,1 → longest run 4 across the week boundary
        Assert.Equal(165, snapshot.StarsTop100);        // 100 + 50 + 10 + 5
        Assert.Equal(2, snapshot.DistinctLanguages);    // C#, Go (null language ignored)
        Assert.Equal(40, snapshot.PullRequests);
        Assert.Equal(50, snapshot.ReviewsAndIssues);    // 30 reviews + 20 issues
        Assert.Equal(120, snapshot.Followers);
    }

    [Fact]
    [Trait("task", "BE-6")]
    [Trait("task", "FR-005")]
    public void An_organization_is_returned_as_identity_only_for_the_not_a_person_policy()
    {
        var owner = new GraphQlRepositoryOwner(
            "Organization", "acme", 999, "https://avatars/acme.png", null, null, null, null);

        var outcome = GitHubResponseMapper.Map(new GraphQlResponse(new GraphQlData(owner), null), Now);

        var found = Assert.IsType<ProfileFetchOutcome.Found>(outcome);
        Assert.Equal(GitHubAccountType.Organization, found.Profile.AccountType);
        Assert.Equal(999, found.Profile.Snapshot.AccountId);
    }

    [Fact]
    [Trait("task", "BE-6")]
    public void A_missing_owner_is_not_found()
    {
        Assert.IsType<ProfileFetchOutcome.NotFound>(
            GitHubResponseMapper.Map(new GraphQlResponse(new GraphQlData(null), null), Now));
    }

    [Fact]
    [Trait("task", "SEC-T-6")]
    public void Graphql_errors_map_to_unavailable()
    {
        var response = new GraphQlResponse(null, [new GraphQlError("API rate limit exceeded", "RATE_LIMITED")]);

        Assert.IsType<ProfileFetchOutcome.Unavailable>(GitHubResponseMapper.Map(response, Now));
    }

    [Fact]
    [Trait("task", "BE-6")]
    public void An_owner_without_a_numeric_id_is_unavailable()
    {
        var owner = new GraphQlRepositoryOwner("User", "octocat", null, "u", Now, null, null, null);

        Assert.IsType<ProfileFetchOutcome.Unavailable>(
            GitHubResponseMapper.Map(new GraphQlResponse(new GraphQlData(owner), null), Now));
    }

    [Fact]
    [Trait("task", "DR-005")]
    public void Resource_limit_is_detected_when_no_owner_resolved_and_every_error_matches()
    {
        // GitHub returns the rejection two ways depending on the query; both must be detected:
        //  data:null …
        Assert.True(GitHubResponseMapper.IsResourceLimited(
            new GraphQlResponse(null, [new GraphQlError("Resource limits for this query exceeded.", "RESOURCE_LIMITS_EXCEEDED")])));
        //  …and data:{repositoryOwner:null} (the windowed-query shape observed live).
        Assert.True(GitHubResponseMapper.IsResourceLimited(
            new GraphQlResponse(new GraphQlData(null), [new GraphQlError("x", "RESOURCE_LIMITS_EXCEEDED")])));

        // Fail-closed: a mixed errors[] is NOT a resource-limit case (stays Unavailable, no fallback).
        Assert.False(GitHubResponseMapper.IsResourceLimited(
            new GraphQlResponse(null,
                [new GraphQlError("x", "RESOURCE_LIMITS_EXCEEDED"), new GraphQlError("y", "RATE_LIMITED")])));

        // Fail-closed: an owner DID resolve (real partial data) ⇒ not a cheap-path trigger.
        var owner = new GraphQlRepositoryOwner("User", "octocat", 1, "u", Now, null, null, null);
        Assert.False(GitHubResponseMapper.IsResourceLimited(
            new GraphQlResponse(new GraphQlData(owner), [new GraphQlError("x", "RESOURCE_LIMITS_EXCEEDED")])));

        // Fail-closed: an unrelated/null error type, or no errors at all, is never a resource limit.
        Assert.False(GitHubResponseMapper.IsResourceLimited(
            new GraphQlResponse(null, [new GraphQlError("x", "RATE_LIMITED")])));
        Assert.False(GitHubResponseMapper.IsResourceLimited(
            new GraphQlResponse(null, [new GraphQlError("x", null)])));
        Assert.False(GitHubResponseMapper.IsResourceLimited(
            new GraphQlResponse(new GraphQlData(null), null)));
    }

    [Fact]
    [Trait("task", "DR-005")]
    public void Reduced_mapping_flags_engagement_unmeasurable_and_keeps_the_cheap_metrics_exact()
    {
        var owner = new GraphQlRepositoryOwner(
            "User", "bagder", 772, "https://avatars/bagder.png", Now.AddDays(-4000),
            new GraphQlFollowers(9000),
            // The reduced query returns only the calendar total; engagement models arrive null/zero.
            new GraphQlContributions(0, 0, 0, new GraphQlContributionCalendar(5000, null)),
            new GraphQlRepositoryConnection([new GraphQlRepository(30000, new GraphQlPrimaryLanguage("C"))]));

        var outcome = GitHubResponseMapper.Map(new GraphQlResponse(new GraphQlData(owner), null), Now, reduced: true);

        var snapshot = Assert.IsType<ProfileFetchOutcome.Found>(outcome).Profile.Snapshot;
        Assert.True(snapshot.EngagementUnmeasurable);
        Assert.Null(snapshot.PullRequests);
        Assert.Null(snapshot.ReviewsAndIssues);
        Assert.Null(snapshot.LongestStreakDays); // unmeasurable, NOT a measured 0
        Assert.Equal(5000, snapshot.ContributionsLastYear);
        Assert.Equal(30000, snapshot.StarsTop100);
        Assert.Equal(9000, snapshot.Followers);
    }
}
