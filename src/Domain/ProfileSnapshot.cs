namespace Domain;

/// <summary>
/// DOM-2 — the immutable, integer-only, time-resolved Domain input (spec §10).
///
/// Determinism (FR-041) is defined relative to a snapshot: identical snapshot ⇒
/// identical <c>CharacterSheet</c>. The Domain is time-free (ADR-0006):
/// Infrastructure pre-computes every time-derived quantity (account age, the
/// 12-month windowed totals, longest streak) into plain integers here — the
/// Domain never reads a clock.
///
/// A <c>null</c>/absent metric is legal and maps to <c>0</c> during derivation,
/// which yields the documented fair floor (FR-013c, Constitution IV).
/// </summary>
public sealed record ProfileSnapshot
{
    /// <summary>
    /// GitHub's immutable numeric account id — the canonical identity anchoring
    /// the determinism seed and the opt-out blocklist (FR-006, ADR-0003).
    /// </summary>
    public required long AccountId { get; init; }

    /// <summary>Total contributions, last 12 months (D-6) — STR + Level.</summary>
    public int? ContributionsLastYear { get; init; }

    /// <summary>Distinct primary languages used (D-5) — DEX.</summary>
    public int? DistinctLanguages { get; init; }

    /// <summary>Account age in days (D-1) — CON + Level tenure.</summary>
    public int? AccountAgeDays { get; init; }

    /// <summary>Longest contribution streak in days (D-7) — CON.</summary>
    public int? LongestStreakDays { get; init; }

    /// <summary>Stars summed over the top-100 starred repos (D-4) — INT.</summary>
    public int? StarsTop100 { get; init; }

    /// <summary>Pull requests opened, last 12 months (D-8) — WIS.</summary>
    public int? PullRequests { get; init; }

    /// <summary>Code reviews + issues, last 12 months (D-9) — WIS.</summary>
    public int? ReviewsAndIssues { get; init; }

    /// <summary>Follower count (D-3) — CHA.</summary>
    public int? Followers { get; init; }

    /// <summary>
    /// True when GitHub could not supply the contribution detail — PRs, reviews, issues,
    /// and the daily streak — within its per-query resource limit (DR-005, FR-017). When
    /// set this flag is AUTHORITATIVE: derivation ignores <see cref="PullRequests"/>,
    /// <see cref="ReviewsAndIssues"/> and <see cref="LongestStreakDays"/> entirely, so a
    /// divergent flag/field state cannot mislead it. Its two effects are WIS becoming
    /// "beyond measure" (FR-017) and CON being derived from account age alone (FR-018).
    /// It never applies to a zero-activity account, whose fields are a genuine measured 0.
    /// </summary>
    public bool EngagementUnmeasurable { get; init; }

    /// <summary>
    /// True when the measured longest streak fills the whole 12-month window (DR-003), so the
    /// TRUE streak runs past what one query can see and its length is unmeasurable (FR-019). Set
    /// by Infrastructure. When true, CON takes the streak at its maximum and is marked "eternal".
    /// </summary>
    public bool StreakAtMeasurableLimit { get; init; }
}
