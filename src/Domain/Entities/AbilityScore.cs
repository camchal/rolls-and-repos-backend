namespace Domain.Entities;

/// <summary>
/// DOM-6 - one of the six abilities as it appears on the finished sheet: the 3–20
/// value (FR-011), the headline metric that drove it and a human explanation
/// (FR-030), and its rank <see cref="TierIndex"/> (FR-050). Score and rank are
/// computed by separate layers (ADR-0011) and co-located here to match the wire
/// contract's ability shape.
///
/// <para><see cref="Unmeasurable"/> (FR-017) and <see cref="Partial"/> (FR-018) are
/// additive flags for the resource-limit degraded path. When <see cref="Unmeasurable"/>
/// is true the ability is "beyond measure" and its <see cref="Value"/>/<see cref="TierIndex"/>
/// are safe floor sentinels the frontend overrides with its own ∞ presentation
/// (ADR-0011 - the backend still emits no name/colour/effect). A default of false keeps
/// the wire contract additive and every existing sheet byte-identical.</para>
///
/// <para><see cref="TierValueThresholds"/> (FR-030) is the raw metric value at the lower
/// bound of each tier - the inverse of the score curve - so the sheet can show the real
/// GitHub numbers behind each tier band. It is present only for single-metric abilities;
/// CON blends two metrics and unmeasurable abilities have no real value, so it is
/// <c>null</c> for those. Nullable + defaulted, so the addition stays additive.</para>
///
/// <para><see cref="Components"/> (FR-030) is the per-ingredient breakdown for a blended
/// ability - set only for CON (account age + longest streak), <c>null</c> otherwise. Each
/// ingredient carries its own value and tier bands, so the sheet can show a range bar per
/// ingredient in place of the meaningless bare scale a blend would otherwise get. Nullable
/// + defaulted, so the addition stays additive.</para>
/// </summary>
public sealed record AbilityScore(
    Ability Ability,
    int Value,
    Metric DrivingMetric,
    string Explanation,
    int TierIndex,
    bool Unmeasurable = false,
    bool Partial = false,
    bool Eternal = false,
    EquatableArray<int>? TierValueThresholds = null,
    EquatableArray<AbilityComponent>? Components = null);
