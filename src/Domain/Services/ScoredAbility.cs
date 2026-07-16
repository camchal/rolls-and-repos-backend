namespace Domain.Services;

/// <summary>
/// The score-layer result for one ability, before ranking (ADR-0011 keeps Score
/// and Rank as separate layers). Carries the 3–20 value, the headline metric that
/// drove it, and the human-readable explanation (FR-030). The rank layer buckets
/// <see cref="Value"/> into a <c>tierIndex</c>; the two are then co-located on the
/// final <c>AbilityScore</c> emitted in the sheet.
/// </summary>
public sealed record ScoredAbility(Ability Ability, int Value, Metric DrivingMetric, string Explanation);
