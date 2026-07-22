using Domain.Entities;

namespace Application;

/// <summary>
/// BE-3 - the hand-written projection from the pure <see cref="CharacterSheet"/> to
/// the transport <see cref="CharacterSheetDto"/> (no AutoMapper - explicitly
/// rejected). It joins in the subject display identity and projects enum outputs to
/// their invariant member names, keeping the wire contract explicit and reviewable.
/// </summary>
public static class CharacterSheetMapper
{
    public static CharacterSheetDto ToDto(
        CharacterSheet sheet, long accountId, string login, string avatarUrl, string? bio = null) =>
        new(
            AccountId: accountId,
            Login: login,
            AvatarUrl: avatarUrl,
            Abilities: sheet.Abilities.Select(ToDto).ToList(),
            Class: sheet.Class.ToString(),
            Level: sheet.Level,
            OverallRank: sheet.OverallRank,
            CalibrationVersion: sheet.CalibrationVersion,
            RankVersion: sheet.RankVersion,
            Bio: bio);

    private static AbilityScoreDto ToDto(AbilityScore ability) =>
        new(
            Ability: ability.Ability.ToString(),
            Value: ability.Value,
            DrivingMetric: ability.DrivingMetric.ToString(),
            Explanation: ability.Explanation,
            TierIndex: ability.TierIndex,
            Unmeasurable: ability.Unmeasurable,
            Partial: ability.Partial,
            Eternal: ability.Eternal,
            TierValueThresholds: ability.TierValueThresholds is { } thresholds ? thresholds.ToArray() : null,
            Components: ability.Components is { } components
                ? components.Select(c => new AbilityComponentDto(c.Metric.ToString(), c.Value, c.TierValueThresholds.ToArray())).ToList()
                : null);
}
