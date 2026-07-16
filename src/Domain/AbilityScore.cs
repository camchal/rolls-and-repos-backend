namespace Domain;

/// <summary>
/// DOM-6 — one derived ability: its value (3–20, FR-011), the metric that drove it and a
/// locale-independent explanation (FR-030), plus its rank tier (FR-050). Immutable.
/// <see cref="TierIndex"/> is assigned by <see cref="RankCalculator"/> once the value is
/// known; before ranking it is 0 and is never emitted in that state (the generator always
/// ranks before building the sheet).
/// </summary>
public sealed record AbilityScore(
    Ability Ability,
    int Value,
    string DrivingMetric,
    string Explanation,
    int TierIndex = 0);
