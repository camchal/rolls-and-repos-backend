using Application.Ports;
using Domain;

namespace Infrastructure.GitHub;

/// <summary>
/// BE-6 — projects a parsed GraphQL response into a <see cref="ProfileFetchOutcome"/>,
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
    public static ProfileFetchOutcome Map(GraphQlResponse response, DateTimeOffset now)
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

        var snapshot = new ProfileSnapshot
        {
            AccountId = accountId,
            ContributionsLastYear = calendar?.TotalContributions,
            DistinctLanguages = DistinctLanguages(owner.Repositories),
            AccountAgeDays = AccountAgeDays(owner.CreatedAt, now),
            LongestStreakDays = LongestStreak(calendar),
            StarsTop100 = StarSum(owner.Repositories),
            PullRequests = contributions?.TotalPullRequestContributions,
            ReviewsAndIssues = ReviewsAndIssues(contributions),
            Followers = owner.Followers?.TotalCount,
        };

        return new ProfileFetchOutcome.Found(new FetchedProfile(snapshot, GitHubAccountType.User, owner.Login, avatarUrl));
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
