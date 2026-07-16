namespace Domain.Calibration;

/// <summary>
/// DOM-3 — the versioned per-metric normalization ceilings (<c>Cmax</c>) plus the
/// <see cref="CalibrationVersion"/> that stamps every sheet (FR-014, FR-015).
///
/// <para>
/// A <c>Cmax</c> is the raw metric value that maps to the top of the log curve
/// (score 20 / Level 20). Ceilings are keyed by <see cref="Metric"/> — not by
/// ability — so a raw value normalizes identically wherever it is used (e.g.
/// contributions drive both STR and Level; account age drives both CON and Level
/// tenure), which prevents two ceilings drifting apart for one underlying metric.
/// </para>
///
/// <para>
/// <b>Table-consistency rule (DOM-3 "done when"):</b> the ceilings below are
/// empirically <i>uncalibrated</i> placeholders (FR-014). Changing any ceiling is
/// a visible behavioral change, so it MUST be accompanied by a bump of
/// <see cref="CalibrationVersion"/> in the same commit. A golden test pins the
/// exact version + ceiling set, so a silent ceiling edit fails the build.
/// </para>
/// </summary>
public sealed record CalibrationTable
{
    public required string CalibrationVersion { get; init; }

    public required IReadOnlyDictionary<Metric, int> Cmax { get; init; }

    /// <summary>The ceiling for a metric, or throw if the table is missing one.</summary>
    public int CeilingFor(Metric metric) =>
        Cmax.TryGetValue(metric, out var ceiling)
            ? ceiling
            : throw new KeyNotFoundException($"No Cmax calibrated for metric '{metric}'.");

    /// <summary>
    /// The current placeholder calibration (FR-014). Median-developer calibration
    /// from ≥150 sampled profiles is deferred; until then output is labeled
    /// <c>v0-uncalibrated</c>. Bump the version when any ceiling changes.
    /// </summary>
    public static CalibrationTable Default { get; } = new()
    {
        CalibrationVersion = "v0-uncalibrated",
        Cmax = new Dictionary<Metric, int>
        {
            [Metric.Contributions]     = 10_000, // an exceptional year of activity
            [Metric.DistinctLanguages] = 15,     // a broad polyglot
            [Metric.AccountAgeDays]    = 5_475,  // ~15 years, near GitHub's own age
            [Metric.LongestStreakDays] = 365,    // a full year unbroken
            [Metric.StarsTop100]       = 50_000, // widely-studied body of work
            [Metric.Engagement]        = 5_000,  // prolific PRs + reviews + issues
            [Metric.Followers]         = 25_000, // a large community following
        },
    };
}
