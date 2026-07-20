using Application.Ports;
using Domain;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-6 - projects a parsed GraphQL response into a <see cref="ProfileFetchOutcome"/>,
/// pre-computing every time-derived quantity into integers so the Domain stays
/// time-free (ADR-0006): account age from <c>createdAt</c> and the current instant,
/// the longest streak from the contribution calendar, the top-100 star sum, and the
/// distinct-language count. A non-User owner is returned as a resolved identity so
/// the handler applies the personal-profiles-only policy (FR-005, ADR-0005); a
/// missing owner is not-found (FR-002); any GraphQL <c>errors[]</c> is treated as a
/// transient failure (SEC-006, FR-040).
/// </summary>
internal static class GitHubResponseMapper
{
    /// <summary>The GraphQL error type GitHub returns (HTTP 200, null data) when a query
    /// exceeds its per-query resource budget - permanent for that account+query, not
    /// transient (DR-005). Matched ordinally against the untrusted upstream string.</summary>
    private const string ResourceLimitsExceeded = "RESOURCE_LIMITS_EXCEEDED";

    /// <summary>The GraphQL contribution window is one year (DR-003); a longest streak that meets
    /// or exceeds it has filled the window, so its true length runs past what we can measure (FR-019).</summary>
    private const int StreakWindowDays = 365;

    /// <summary>
    /// True iff this is a whole-query resource-limit rejection: no owner resolved AND
    /// <em>every</em> error is <c>RESOURCE_LIMITS_EXCEEDED</c> (DR-005). GitHub returns this
    /// as either <c>data:null</c> or <c>data:{repositoryOwner:null}</c> (the shape depends on
    /// the query), so the owner-null check covers both. Fail-closed - a mixed/unrecognized
    /// <c>errors[]</c>, or a rejection that still resolved an owner (real partial data), is
    /// NOT a resource-limit case and stays on the Unavailable path via <see cref="Map"/>. The
    /// caller checks this only on the primary response, never the reduced one, so a fallback
    /// can never itself trigger another fallback.
    /// </summary>
    public static bool IsResourceLimited(GraphQlResponse response) =>
        response.Data?.RepositoryOwner is null
        && response.Errors is { Count: > 0 } errors
        && errors.All(e => string.Equals(e.Type, ResourceLimitsExceeded, StringComparison.Ordinal));

    /// <summary>
    /// Project a parsed response into an outcome. <paramref name="reduced"/> marks the
    /// response as coming from the reduced fallback query (DR-005): the engagement detail
    /// (PRs/reviews/issues + daily streak) was never requested, so it is recorded as
    /// unmeasurable rather than a measured zero. Any <c>errors[]</c> here - including on a
    /// reduced response - maps to Unavailable (fail-closed, terminal).
    /// </summary>
    public static ProfileFetchOutcome Map(GraphQlResponse response, DateTimeOffset now, bool reduced = false)
    {
        if (response.Errors is { Count: > 0 })
        {
            return ProfileFetchOutcome.Unavailable.Instance;
        }

        var owner = response.Data?.RepositoryOwner;
        if (owner is null)
        {
            return ProfileFetchOutcome.NotFound.Instance;
        }

        // A resolvable owner must carry the canonical numeric identity; absence is anomalous.
        if (owner.DatabaseId is not { } accountId || owner.Login is null)
        {
            return ProfileFetchOutcome.Unavailable.Instance;
        }

        var accountType = owner.TypeName == "User" ? GitHubAccountType.User : GitHubAccountType.Organization;
        var avatarUrl = owner.AvatarUrl ?? string.Empty;

        // Non-User: hand back identity only; the handler refuses before any derivation,
        // so the snapshot's derived metrics are intentionally absent.
        if (accountType != GitHubAccountType.User)
        {
            var identityOnly = new ProfileSnapshot { AccountId = accountId };
            return new ProfileFetchOutcome.Found(new FetchedProfile(identityOnly, accountType, owner.Login, avatarUrl));
        }

        var contributions = owner.ContributionsCollection;
        var calendar = contributions?.ContributionCalendar;
        var longestStreak = reduced ? null : LongestStreak(calendar);

        // On the reduced fallback the engagement detail was not requested, so it is
        // unmeasurable (null + flag), NOT a measured zero (DR-005, FR-017/018). The
        // contribution total, stars, languages, age, and followers are still exact.
        var snapshot = new ProfileSnapshot
        {
            AccountId = accountId,
            ContributionsLastYear = calendar?.TotalContributions,
            DistinctLanguages = DistinctLanguages(owner.Repositories),
            AccountAgeDays = AccountAgeDays(owner.CreatedAt, now),
            LongestStreakDays = longestStreak,
            StarsTop100 = StarSum(owner.Repositories),
            PullRequests = reduced ? null : contributions?.TotalPullRequestContributions,
            ReviewsAndIssues = reduced ? null : ReviewsAndIssues(contributions),
            Followers = owner.Followers?.TotalCount,
            EngagementUnmeasurable = reduced,
            // A streak that fills the whole 12-month window runs past what we can see, so its
            // true length is unmeasurable and it is marked "eternal" (FR-019).
            StreakAtMeasurableLimit = longestStreak is >= StreakWindowDays,
        };

        return new ProfileFetchOutcome.Found(
            new FetchedProfile(snapshot, GitHubAccountType.User, owner.Login, avatarUrl, owner.Bio));
    }

    private static int? AccountAgeDays(DateTimeOffset? createdAt, DateTimeOffset now) =>
        createdAt is { } created ? Math.Max(0, (int)(now - created).TotalDays) : null;

    /// <summary>Longest run of consecutive days with any contribution, across the whole calendar (D-7).</summary>
    private static int? LongestStreak(GraphQlContributionCalendar? calendar)
    {
        if (calendar?.Weeks is not { } weeks)
        {
            return null;
        }

        var longest = 0;
        var current = 0;
        foreach (var week in weeks)
        {
            foreach (var day in week.ContributionDays ?? [])
            {
                if (day.ContributionCount > 0)
                {
                    current++;
                    longest = Math.Max(longest, current);
                }
                else
                {
                    current = 0;
                }
            }
        }

        return longest;
    }

    /// <summary>Sum of stars over the top-100 starred owned, non-fork repos (D-4, DR-004).</summary>
    private static int? StarSum(GraphQlRepositoryConnection? repositories) =>
        repositories?.Nodes is { } nodes ? nodes.Sum(repo => repo.StargazerCount) : null;

    /// <summary>Distinct primary languages across those same repos (D-5).</summary>
    private static int? DistinctLanguages(GraphQlRepositoryConnection? repositories) =>
        repositories?.Nodes is { } nodes
            ? nodes.Select(repo => repo.PrimaryLanguage?.Name).OfType<string>().Distinct(StringComparer.Ordinal).Count()
            : null;

    private static int? ReviewsAndIssues(GraphQlContributions? contributions) =>
        contributions is null
            ? null
            : contributions.TotalPullRequestReviewContributions + contributions.TotalIssueContributions;
}
