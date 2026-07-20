namespace Domain.Ranking;

/// <summary>
/// DOM-4 - the versioned rank-threshold table that buckets a 3–20 ability score
/// into a <c>tierIndex</c> (0…N-1) (FR-050, ADR-0011).
///
/// <para>
/// The table is pure data: an ascending list of inclusive lower-bound scores, one
/// per tier, where the index is the <c>tierIndex</c>. The number of tiers is the
/// length of the list (FR-056) - changeable with no logic change. The Domain
/// emits only the numeric index and <see cref="RankVersion"/>; tier names,
/// colors, gradients, and effects live entirely in the frontend rank-theme map
/// (FR-052, FR-057, ADR-0011). The lowest tier is therefore inherently dignified -
/// the backend attaches no shaming label (FR-054).
/// </para>
///
/// <para>
/// The first look is intended to be thrown away (ADR-0011), so these v0 bounds are
/// a reasonable default over the 3–20 range, not a calibrated result.
/// </para>
/// </summary>
public sealed record RankThresholdTable
{
    public required string RankVersion { get; init; }

    /// <summary>Ascending inclusive lower-bound score for each tier; index == tierIndex.</summary>
    public required IReadOnlyList<int> LowerBounds { get; init; }

    /// <summary>Number of tiers = table length (FR-056).</summary>
    public int TierCount => LowerBounds.Count;

    /// <summary>
    /// v0 default: six tiers spanning the 3–20 score range -
    /// [3–7] [8–10] [11–13] [14–16] [17–19] [20].
    /// </summary>
    public static RankThresholdTable Default { get; } = new()
    {
        RankVersion = "v0",
        LowerBounds = new[] { 3, 8, 11, 14, 17, 20 },
    };
}
