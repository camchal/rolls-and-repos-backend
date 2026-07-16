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
/// explanation (FR-030), and the numeric rank <c>tierIndex</c> (FR-050).</summary>
public sealed record AbilityScoreDto(
    string Ability,
    int Value,
    string DrivingMetric,
    string Explanation,
    int TierIndex);
