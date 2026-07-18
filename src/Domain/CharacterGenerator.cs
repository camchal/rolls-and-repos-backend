using Domain.Calibration;
using Domain.Entities;
using Domain.Ranking;
using Domain.Services;

namespace Domain;

/// <summary>
/// The single pure derivation entry point: <see cref="ProfileSnapshot"/> →
/// <see cref="CharacterSheet"/> (architecture §5). It orchestrates the derivation
/// services in order — score, class, level, rank — and assembles the aggregate.
/// It is a pure function of its inputs: no clock, no randomness, no IO (NFR-005,
/// ADR-0006), so identical inputs yield a byte-identical sheet (FR-041).
/// </summary>
public static class CharacterGenerator
{
    /// <summary>Derive using the current default calibration and rank tables.</summary>
    public static CharacterSheet Generate(ProfileSnapshot snapshot) =>
        Generate(snapshot, CalibrationTable.Default, RankThresholdTable.Default);

    public static CharacterSheet Generate(
        ProfileSnapshot snapshot, CalibrationTable calibration, RankThresholdTable rankTable)
    {
        var scored = AbilityScoreCalculator.Calculate(snapshot, calibration);
        var highestAbility = ClassAssigner.HighestAbility(scored);

        var abilities = scored
            .Select(a => new AbilityScore(
                a.Ability, a.Value, a.DrivingMetric, a.Explanation, RankCalculator.TierOf(a.Value, rankTable),
                a.Unmeasurable, a.Partial, a.Eternal, ThresholdsFor(a, calibration, rankTable)))
            .ToList();

        var highestValue = scored.First(a => a.Ability == highestAbility).Value;

        return new CharacterSheet
        {
            Abilities = abilities,
            Class = AbilityClasses.ForAbility(highestAbility),
            Level = LevelCalculator.Calculate(snapshot, calibration),
            OverallRank = RankCalculator.TierOf(highestValue, rankTable), // FR-051: tier of the class-defining ability
            CalibrationVersion = calibration.CalibrationVersion,
            RankVersion = rankTable.RankVersion,
        };
    }

    // The raw tier bands (FR-030) exist only for single-metric abilities: CON blends two
    // metrics (FR-013b) and an unmeasurable ability has no real value (FR-017), so both
    // omit them and the frontend shows the bare scale bar.
    private static EquatableArray<int>? ThresholdsFor(
        ScoredAbility ability, CalibrationTable calibration, RankThresholdTable rankTable) =>
        ability.Unmeasurable || ability.Ability == Ability.Con
            ? null
            : TierValueBreakpoints.ForMetric(calibration.CeilingFor(ability.DrivingMetric), rankTable);
}
