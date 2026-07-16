namespace Domain;

/// <summary>
/// DOM-3 — versioned ceilings (Cmax) for logarithmic normalization (FR-013, FR-014). A Cmax is
/// the metric value that maps to the top of the curve. These are UNCALIBRATED placeholders;
/// real calibration (median developer ≈ 11, from ≥150 sampled profiles) is deferred (FR-014).
/// Any change to a value MUST bump <see cref="Version"/> so it is a visible version change,
/// never silent drift (FR-015); a consistency test (DOM-3) fails if a value changes without one.
/// </summary>
public sealed record CalibrationTable(
    string Version,
    long Contributions,
    long DistinctLanguages,
    long AccountAgeDays,
    long LongestStreakDays,
    long Stars,
    long WisActivity,
    long Followers)
{
    /// <summary>The current uncalibrated placeholder set (FR-014). Level reuses Contributions + AccountAgeDays.</summary>
    public static CalibrationTable Default { get; } = new(
        Version: "v0-uncalibrated",
        Contributions: 5000,
        DistinctLanguages: 15,
        AccountAgeDays: 5475,   // ~15 years
        LongestStreakDays: 365,
        Stars: 10000,
        WisActivity: 2000,
        Followers: 5000);
}
