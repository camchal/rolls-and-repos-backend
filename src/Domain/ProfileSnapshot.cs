namespace Domain;

/// <summary>
/// DOM-2 — the immutable, time-resolved, numeric-only input to all derivation (spec §10).
/// Infrastructure pre-computes every time-derived quantity (age, 12-month windows, streak)
/// so the Domain never touches a clock (NFR-005, ADR-0006). A null metric means "absent" and
/// is treated as 0 by derivation (FR-013c). No PII (login/name/avatar) ever enters the Domain.
/// </summary>
/// <param name="AccountId">GitHub's immutable numeric id — canonical identity (FR-006, ADR-0003).</param>
/// <param name="ContributionsLast12Months">Contribution-calendar total, last 12 mo (D-6) → STR.</param>
/// <param name="DistinctLanguageCount">Distinct primary languages across owned repos (D-5) → DEX.</param>
/// <param name="AccountAgeDays">Whole days since account creation (D-1) → half of CON, part of Level.</param>
/// <param name="LongestStreakDays">Longest daily contribution streak, in days (D-7) → half of CON.</param>
/// <param name="TopRepoStarSum">Stars summed over the top-100 starred owned, non-fork repos (D-4, DR-004) → INT.</param>
/// <param name="PullRequestsLast12Months">PRs opened, last 12 mo (D-8) → part of WIS.</param>
/// <param name="ReviewsLast12Months">Code reviews, last 12 mo (D-9) → part of WIS.</param>
/// <param name="IssuesLast12Months">Issues opened, last 12 mo (D-9) → part of WIS.</param>
/// <param name="Followers">Follower count (D-3) → CHA.</param>
public sealed record ProfileSnapshot(
    long AccountId,
    int? ContributionsLast12Months,
    int? DistinctLanguageCount,
    int? AccountAgeDays,
    int? LongestStreakDays,
    long? TopRepoStarSum,
    int? PullRequestsLast12Months,
    int? ReviewsLast12Months,
    int? IssuesLast12Months,
    int? Followers);
