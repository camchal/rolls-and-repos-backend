namespace Domain.Tests;

public sealed class MonotonicityTests
{
    private static readonly CharacterGenerator Gen = CharacterGenerator.Default;

    // FR-013d + FR-053: raising a metric never lowers its ability's score OR its tier.
    // A range-based property check across a wide sweep of the driving metric.
    [Theory]
    [Trait("task", "QA-4")]
    [InlineData(Ability.STR)]
    [InlineData(Ability.DEX)]
    [InlineData(Ability.CON)]
    [InlineData(Ability.INT)]
    [InlineData(Ability.WIS)]
    [InlineData(Ability.CHA)]
    public void Raising_a_metric_never_lowers_score_or_tier(Ability ability)
    {
        var previousScore = int.MinValue;
        var previousTier = int.MinValue;
        for (long v = 0; v <= 12000; v += 20)
        {
            var score = Gen.Generate(SnapshotFor(ability, v)).Abilities.First(a => a.Ability == ability);
            Assert.True(score.Value >= previousScore, $"{ability} score fell at v={v}");
            Assert.True(score.TierIndex >= previousTier, $"{ability} tier fell at v={v}");
            previousScore = score.Value;
            previousTier = score.TierIndex;
        }
    }

    private static ProfileSnapshot SnapshotFor(Ability ability, long v) => ability switch
    {
        Ability.STR => Zero() with { ContributionsLast12Months = (int)v },
        Ability.DEX => Zero() with { DistinctLanguageCount = (int)v },
        Ability.CON => Zero() with { AccountAgeDays = (int)v, LongestStreakDays = (int)v },
        Ability.INT => Zero() with { TopRepoStarSum = v },
        Ability.WIS => Zero() with { PullRequestsLast12Months = (int)v },
        Ability.CHA => Zero() with { Followers = (int)v },
        _ => Zero(),
    };

    private static ProfileSnapshot Zero() => new(1, 0, 0, 0, 0, 0, 0, 0, 0, 0);
}
