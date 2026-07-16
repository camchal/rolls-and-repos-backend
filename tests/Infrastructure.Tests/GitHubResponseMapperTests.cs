using Application.Ports;
using Infrastructure.GitHub;

namespace Infrastructure.Tests;

/// <summary>
/// BE-6 — response → <see cref="Domain.ProfileSnapshot"/> mapping (DR-002/003/004,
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
}
