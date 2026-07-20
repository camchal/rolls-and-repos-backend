using Domain.Calibration;
using Domain.Ranking;
using Domain.Services;

namespace Domain.Tests;

/// <summary>
/// FR-030 - the raw tier bands that explain a single-metric score. Each threshold must be
/// the exact raw value where the score curve first reaches that tier, so a band boundary
/// shown to a user maps to precisely the tier that value earns. CON (a blend) and
/// unmeasurable abilities carry no band.
/// </summary>
public sealed class TierValueBreakpointsTests
{
    private static readonly RankThresholdTable Ranks = RankThresholdTable.Default;

    public static IEnumerable<object[]> Ceilings() =>
        CalibrationTable.Default.Cmax.Values.Distinct().Select(c => new object[] { c });

    [Theory]
    [Trait("task", "FR-030")]
    [MemberData(nameof(Ceilings))]
    public void Each_threshold_is_the_exact_value_where_its_tier_begins(int cmax)
    {
        var thresholds = TierValueBreakpoints.ForMetric(cmax, Ranks);

        Assert.Equal(Ranks.TierCount, thresholds.Count);
        Assert.Equal(0, thresholds[0]); // the lowest tier starts at value 0

        for (var tier = 1; tier < thresholds.Count; tier++)
        {
            var tierScore = Ranks.LowerBounds[tier];
            var at = thresholds[tier];

            Assert.True(Normalizer.Score(at, cmax) >= tierScore,
                $"value {at} should reach tier score {tierScore} (cmax {cmax}).");
            Assert.True(Normalizer.Score(at - 1, cmax) < tierScore,
                $"value {at - 1} should NOT yet reach tier score {tierScore} (cmax {cmax}).");
        }
    }

    [Theory]
    [Trait("task", "FR-030")]
    [MemberData(nameof(Ceilings))]
    public void Thresholds_are_strictly_increasing(int cmax)
    {
        var thresholds = TierValueBreakpoints.ForMetric(cmax, Ranks);
        for (var tier = 1; tier < thresholds.Count; tier++)
        {
            Assert.True(thresholds[tier] > thresholds[tier - 1],
                $"threshold {tier} ({thresholds[tier]}) not above {tier - 1} ({thresholds[tier - 1]}), cmax {cmax}.");
        }
    }

    [Fact]
    [Trait("task", "FR-030")]
    public void Single_metric_abilities_carry_bands_but_con_does_not()
    {
        var sheet = CharacterGenerator.Generate(new ProfileSnapshot
        {
            AccountId = 1,
            ContributionsLastYear = 500,
            DistinctLanguages = 4,
            AccountAgeDays = 1200,
            LongestStreakDays = 30,
            StarsTop100 = 50,
            PullRequests = 40,
            ReviewsAndIssues = 20,
            Followers = 15,
        });

        foreach (var ability in sheet.Abilities)
        {
            if (ability.Ability == Ability.Con)
            {
                Assert.Null(ability.TierValueThresholds); // blends account age + streak
            }
            else
            {
                Assert.NotNull(ability.TierValueThresholds);
                Assert.Equal(Ranks.TierCount, ability.TierValueThresholds!.Value.Count);
            }
        }
    }

    [Fact]
    [Trait("task", "FR-030")]
    public void An_unmeasurable_ability_has_no_band()
    {
        var sheet = CharacterGenerator.Generate(new ProfileSnapshot
        {
            AccountId = 1,
            AccountAgeDays = 1200,
            EngagementUnmeasurable = true,
        });

        var wis = sheet.Abilities.Single(a => a.Ability == Ability.Wis);
        Assert.True(wis.Unmeasurable);
        Assert.Null(wis.TierValueThresholds);
    }
}
