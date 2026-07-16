namespace Domain;

/// <summary>
/// The public-GitHub metrics that drive derivation (spec §5, FR-012). Every
/// metric is a pre-computed, time-resolved integer on the <see cref="ProfileSnapshot"/>
/// (ADR-0006); each carries its own calibration ceiling in the
/// <c>CalibrationTable</c> so identical raw values normalize identically wherever
/// they are used (e.g. contributions feed both STR and Level).
/// </summary>
public enum Metric
{
    /// <summary>Total contributions in the last 12 months (D-6) — drives STR and Level.</summary>
    Contributions,

    /// <summary>Count of distinct primary languages (D-5) — drives DEX.</summary>
    DistinctLanguages,

    /// <summary>Account age in days (D-1) — drives CON and Level tenure.</summary>
    AccountAgeDays,

    /// <summary>Longest contribution streak in days (D-7) — drives CON.</summary>
    LongestStreakDays,

    /// <summary>Stars summed over the top-100 starred repos (D-4) — drives INT.</summary>
    StarsTop100,

    /// <summary>PRs + reviews + issues in the last 12 months (D-8 + D-9) — drives WIS.</summary>
    Engagement,

    /// <summary>Follower count (D-3) — drives CHA.</summary>
    Followers,
}
