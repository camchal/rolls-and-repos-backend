namespace Domain.Tests;

public sealed class RankTierTests
{
    private static readonly RankThresholdTable Table = RankThresholdTable.Default;

    // FR-056: number of tiers = table length.
    [Fact]
    [Trait("task", "QA-6")]
    public void Tier_count_equals_table_length() => Assert.Equal(6, Table.TierCount);

    // FR-050: bucketing boundaries for the default table [3,6,9,12,15,18].
    [Theory]
    [Trait("task", "QA-6")]
    [InlineData(3, 0)]
    [InlineData(5, 0)]
    [InlineData(6, 1)]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    [InlineData(11, 2)]
    [InlineData(12, 3)]
    [InlineData(14, 3)]
    [InlineData(15, 4)]
    [InlineData(17, 4)]
    [InlineData(18, 5)]
    [InlineData(20, 5)]
    public void Buckets_score_into_expected_tier(int score, int expectedTier) =>
        Assert.Equal(expectedTier, Table.TierFor(score));

    // FR-053: tierIndex non-decreasing across the whole 3-20 range.
    [Fact]
    [Trait("task", "QA-6")]
    public void Tier_is_non_decreasing_in_score()
    {
        var previous = 0;
        for (var score = 3; score <= 20; score++)
        {
            var tier = Table.TierFor(score);
            Assert.True(tier >= previous, $"tier dropped at score {score}");
            previous = tier;
        }
    }

    // FR-051: overall rank = tier of the highest ability (the class-determining one).
    [Fact]
    [Trait("task", "QA-6")]
    public void Overall_rank_is_tier_of_highest_ability()
    {
        var sheet = CharacterGenerator.Default.Generate(new(1, 0, 0, 0, 0, CalibrationTable.Default.Stars, 0, 0, 0, 0));
        var intTier = sheet.Abilities.First(a => a.Ability == Ability.INT).TierIndex;
        Assert.Equal(intTier, sheet.OverallTierIndex);
        Assert.Equal(5, sheet.OverallTierIndex);   // INT = 20 -> top tier
    }

    // FR-055: every sheet is stamped with the rank version.
    [Fact]
    [Trait("task", "QA-6")]
    public void Sheet_carries_rank_version() =>
        Assert.Equal("v0", CharacterGenerator.Default.Generate(new(1, 0, 0, 0, 0, 0, 0, 0, 0, 0)).RankVersion);
}
