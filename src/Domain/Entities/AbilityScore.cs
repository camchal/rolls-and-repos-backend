namespace Domain.Entities;

/// <summary>
/// DOM-6 — one of the six abilities as it appears on the finished sheet: the 3–20
/// value (FR-011), the headline metric that drove it and a human explanation
/// (FR-030), and its rank <see cref="TierIndex"/> (FR-050). Score and rank are
/// computed by separate layers (ADR-0011) and co-located here to match the wire
/// contract's ability shape.
/// </summary>
public sealed record AbilityScore(
    Ability Ability,
    int Value,
    Metric DrivingMetric,
    string Explanation,
    int TierIndex);
