namespace Domain.Calibration;

/// <summary>
/// DOM-3 - the versioned per-metric normalization ceilings (<c>Cmax</c>) plus the
/// <see cref="CalibrationVersion"/> that stamps every sheet (FR-014, FR-015).
///
/// <para>
/// A <c>Cmax</c> is the raw metric value that maps to the top of the log curve
/// (score 20 / Level 20). Ceilings are keyed by <see cref="Metric"/> - not by
/// ability - so a raw value normalizes identically wherever it is used (e.g.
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
    /// The <c>v2-firehose</c> calibration (FR-014), fit from n=490 real, active
    /// developers sampled off the public Events firehose (<c>scripts/calibrate</c>) with
    /// bots/orgs/automation filtered out. Anchored for SPREAD: each unbounded ceiling is
    /// set so the sample's 95th percentile scores ~19, keeping 95% of devs below 19 so
    /// standouts still differentiate. Account age and streak are HARD caps rather than
    /// percentiles - they are physically bounded (GitHub's own age; the 1-year
    /// contribution window), so their ceilings are real limits, which fixes the
    /// previously-unreachable top tiers. Bump the version when any ceiling changes; a
    /// golden test pins version + ceilings so a silent edit fails the build (regenerate
    /// the fixtures with UPDATE_GOLDEN=1).
    /// </summary>
    public static CalibrationTable Default { get; } = new()
    {
        CalibrationVersion = "v2-firehose",
        Cmax = new Dictionary<Metric, int>
        {
            [Metric.Contributions]     = 9_700, // sample p95 ~5.6k; a very active dev anchors ~19
            [Metric.DistinctLanguages] = 12,    // sample p95 ~10 (max observed 19); 12 distinct langs is exceptional
            [Metric.AccountAgeDays]    = 6_700, // HARD cap: GitHub's own age (~18 yrs); oldest sampled acct ~6.7k days
            [Metric.LongestStreakDays] = 365,   // HARD cap: the 1-year contribution window; a full year is "eternal" (FR-019)
            [Metric.StarsTop100]       = 350,   // sample p95 ~247; a notable body of work anchors ~19
            [Metric.Engagement]        = 1_100, // sample p95 ~720 PRs/reviews/issues
            [Metric.Followers]         = 138,   // sample p95 ~103 followers
        },
    };
}
