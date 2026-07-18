namespace Domain.Services;

/// <summary>
/// The score-layer result for one ability, before ranking (ADR-0011 keeps Score
/// and Rank as separate layers). Carries the 3–20 value, the headline metric that
/// drove it, and the human-readable explanation (FR-030). The rank layer buckets
/// <see cref="Value"/> into a <c>tierIndex</c>; the two are then co-located on the
/// final <c>AbilityScore</c> emitted in the sheet.
///
/// <para><see cref="Unmeasurable"/> marks an ability GitHub could not measure at all
/// (WIS when contribution detail exceeds the resource limit, FR-017): it is "beyond
/// measure", excluded from class/rank contention, and its <see cref="Value"/> is a
/// safe floor sentinel. <see cref="Partial"/> marks an ability measured from a subset
/// of its metrics (CON from account age alone when the streak is unmeasurable, FR-018):
/// still a real 3–20 score, but derived from fewer inputs and explained as such.</para>
/// </summary>
public sealed record ScoredAbility(
    Ability Ability,
    int Value,
    Metric DrivingMetric,
    string Explanation,
    bool Unmeasurable = false,
    bool Partial = false,
    bool Eternal = false);
