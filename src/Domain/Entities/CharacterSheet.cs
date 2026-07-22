namespace Domain.Entities;

/// <summary>
/// DOM-13 - the derived character aggregate: six ability scores, the class, the
/// level, the overall rank, and the version stamps (FR-031, FR-015, FR-055).
///
/// It carries only <i>derived</i> facts. Subject display fields (login, name,
/// avatar) are not derivation outputs and are joined in at the Application DTO
/// boundary, not here - keeping the pure core free of subject-controlled display
/// strings. Being a pure function of the snapshot, an identical snapshot always
/// produces an identical sheet (FR-041).
/// </summary>
public sealed record CharacterSheet
{
    /// <summary>The six ability scores, in canonical STR, DEX, CON, INT, WIS, CHA order.</summary>
    public required IReadOnlyList<AbilityScore> Abilities { get; init; }

    public required CharacterClass Class { get; init; }

    /// <summary>Character level, 1–20 (FR-022).</summary>
    public required int Level { get; init; }

    /// <summary>Overall rank: the <c>tierIndex</c> of the highest ability score (FR-051).</summary>
    public required int OverallRank { get; init; }

    /// <summary>Identifies the calibration constant set that produced this sheet (FR-015).</summary>
    public required string CalibrationVersion { get; init; }

    /// <summary>Identifies the rank-threshold table that produced the tiers (FR-055).</summary>
    public required string RankVersion { get; init; }
}
