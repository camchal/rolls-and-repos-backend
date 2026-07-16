namespace Domain;

/// <summary>
/// DOM-13 — the derived character (spec §10): the six ability scores, the class, the level, the
/// overall rank tier, and the versions that produced it (FR-031, FR-015, FR-055). Identical
/// inputs yield an identical sheet (FR-041). No PII lives here — display name and avatar are
/// attached later, at the Application/Api boundary.
/// </summary>
public sealed record CharacterSheet(
    IReadOnlyList<AbilityScore> Abilities,
    CharacterClass Class,
    int Level,
    int OverallTierIndex,
    string CalibrationVersion,
    string RankVersion);
