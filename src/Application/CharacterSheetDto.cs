namespace Application;

/// <summary>
/// BE-3 — the transport shape returned to the Api and stored for warm cache hits.
/// It joins the derived <see cref="Domain.Entities.CharacterSheet"/> with the
/// subject display identity (numeric id, login, avatar) at this boundary — the
/// pure core never carries subject-controlled strings (ADR-0001). Enum-typed
/// derivation outputs are projected to their stable string names by the
/// hand-written mapper. Per ADR-0011 the sheet emits only the numeric
/// <c>tierIndex</c> and the version stamps — never tier names, colors, or effects,
/// which live in the frontend rank-theme map.
/// </summary>
public sealed record CharacterSheetDto(
    long AccountId,
    string Login,
    string AvatarUrl,
    IReadOnlyList<AbilityScoreDto> Abilities,
    string Class,
    int Level,
    int OverallRank,
    string CalibrationVersion,
    string RankVersion);

/// <summary>One ability on the wire: the 3–20 value, its driving metric and human
/// explanation (FR-030), and the numeric rank <c>tierIndex</c> (FR-050).
///
/// <para><c>Unmeasurable</c> (FR-017) is true when GitHub could not measure the ability
/// at all (WIS, beyond measure) — the frontend renders it as ∞, ignoring <c>Value</c>.
/// <c>Partial</c> (FR-018) is true when it was measured from a subset of its metrics
/// (CON from account age alone) — still a real 3–20 value, annotated as partial. Both
/// default to false, so the field addition is additive and every existing sheet is
/// byte-identical. The backend still emits no ∞/name/colour (ADR-0011).</para>
///
/// <para><c>TierValueThresholds</c> (FR-030) is the raw metric value at the lower bound
/// of each tier, so the frontend can label each tier band with the real GitHub numbers
/// behind it. It is present only for single-metric abilities and <c>null</c> for CON (a
/// blend) and unmeasurable abilities. Nullable, so the addition stays additive.</para></summary>
public sealed record AbilityScoreDto(
    string Ability,
    int Value,
    string DrivingMetric,
    string Explanation,
    int TierIndex,
    bool Unmeasurable = false,
    bool Partial = false,
    bool Eternal = false,
    IReadOnlyList<int>? TierValueThresholds = null);
