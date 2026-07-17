using Domain.Ranking;

namespace Domain.Services;

/// <summary>
/// DOM-11 — the raw metric value at the lower bound of each rank tier: the inverse of
/// <see cref="Normalizer.Score"/> at every tier threshold. Lets the sheet explain a
/// single-metric ability's 3–20 score as the band of real GitHub numbers behind each
/// tier (FR-030). Pure and deterministic, and pinned against the real scorer so a
/// displayed boundary maps to exactly the tier that value would earn.
///
/// <para>Only single-metric abilities have a meaningful raw band. CON blends two metrics
/// (account age + streak, FR-013b) and an unmeasurable ability has no real value at all
/// (FR-017), so the caller omits both — the frontend shows the scale bar without raw
/// numbers for those.</para>
/// </summary>
public static class TierValueBreakpoints
{
    /// <summary>
    /// For each tier, the smallest raw metric value that earns that tier's lowest score
    /// under <paramref name="cmax"/>. Index == tierIndex; element 0 is 0 (the score floor
    /// is reached at value 0). The band for tier <c>i</c> is
    /// <c>[result[i], result[i+1] - 1]</c>, and the top tier is <c>[result[last], ∞)</c>.
    /// </summary>
    public static EquatableArray<int> ForMetric(int cmax, RankThresholdTable rankTable)
    {
        var thresholds = new int[rankTable.TierCount];
        for (var tier = 0; tier < rankTable.TierCount; tier++)
        {
            thresholds[tier] = MinValueForScore(rankTable.LowerBounds[tier], cmax);
        }

        return new EquatableArray<int>(thresholds);
    }

    /// <summary>The smallest value <c>v</c> with <c>Normalizer.Score(v, cmax) &gt;= targetScore</c>.</summary>
    private static int MinValueForScore(int targetScore, int cmax)
    {
        // Score 3 is the floor (v = 0 → 3), so the lowest tier always starts at 0.
        if (targetScore <= 3)
        {
            return 0;
        }

        // Continuous crossover where rounding first tips up to targetScore:
        //   3 + 17·f = targetScore − 0.5   ⇒   f = (targetScore − 3.5) / 17,
        // and f = log10(1+v) / log10(1+cmax)   ⇒   v = (1+cmax)^f − 1.
        var f = (targetScore - 3.5) / 17.0;
        var estimate = Math.Pow(1 + cmax, f) - 1;
        var v = Math.Max(0, (int)Math.Floor(estimate));

        // Pin the exact integer boundary against the real scorer (robust to float error).
        while (v > 0 && Normalizer.Score(v - 1, cmax) >= targetScore)
        {
            v--;
        }

        while (Normalizer.Score(v, cmax) < targetScore)
        {
            v++;
        }

        return v;
    }
}
