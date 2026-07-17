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
    /// The <c>v1-pilot</c> calibration (FR-014), fit from a sample of real active
    /// developers (n=66, sourced from the public Events firehose then filtered for
    /// bots/throwaways). Anchored for SPREAD, not a flat median: the "everyone-does-it"
    /// metrics (contributions, age, languages) sit solidly above the floor for any
    /// active dev, while the achievement metrics (stars, followers) anchor a high
    /// percentile so most devs sit low and standouts differentiate the character.
    /// Still a pilot — ≥150 samples would firm the exact ceilings. Bump the version
    /// when any ceiling changes; a golden test pins version + ceilings so a silent edit
    /// fails the build.
    /// </summary>
    public static CalibrationTable Default { get; } = new()
    {
        CalibrationVersion = "v1-pilot",
        Cmax = new Dictionary<Metric, int>
        {
            [Metric.Contributions]     = 14_000, // median ~780/yr; anchored so p99 (~8k) reaches ~19
            [Metric.DistinctLanguages] = 49,     // median ~4 distinct primary languages
            [Metric.AccountAgeDays]    = 39_000, // high: age barely varies among real devs
            [Metric.LongestStreakDays] = 509,    // median ~12-day streak; a year-plus streak is "eternal" (FR-019)
            [Metric.StarsTop100]       = 440,    // median ~2 stars; a notable body of work anchors ~17
            [Metric.Engagement]        = 2_900,  // achievement-shaped; the p90 dev anchors ~17
            [Metric.Followers]         = 180,    // median dev ~6 followers; ~70 anchors ~17
        },
    };
}
