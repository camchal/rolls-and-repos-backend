using Domain;
using Domain.Calibration;
using Domain.Entities;

namespace Domain.Tests;

/// <summary>
/// QA-4 — the monotonicity property (FR-013d, FR-053, NFR-006): more of a driving
/// metric never lowers that ability's score or tier, and more experience never
/// lowers the level. Verified by sweeping each metric across its range while
/// holding the others fixed.
/// </summary>
public sealed class MonotonicityTests
{
    private static readonly CalibrationTable Calibration = CalibrationTable.Default;

    /// <summary>Dense sampling: every integer through 200, then coarse steps to 2×Cmax.</summary>
    private static IEnumerable<int> Sweep(int cmax)
    {
        for (var v = 0; v <= 200; v++)
        {
            yield return v;
        }

        var step = Math.Max(1, cmax / 250);
        for (var v = 200; v <= cmax * 2; v += step)
        {
            yield return v;
        }
    }

    public static IEnumerable<object[]> SingleMetricAbilities()
    {
        yield return [Ability.Str, Metric.Contributions];
        yield return [Ability.Dex, Metric.DistinctLanguages];
        yield return [Ability.Int, Metric.StarsTop100];
        yield return [Ability.Cha, Metric.Followers];
    }

    [Theory]
    [Trait("task", "QA-4")]
    [MemberData(nameof(SingleMetricAbilities))]
    public void Ability_score_and_tier_never_decrease_as_its_metric_grows(Ability ability, Metric metric)
    {
        AssertAbilityNonDecreasing(ability, metric, (snapshot, value) => Set(snapshot, metric, value));
    }

    [Fact]
    [Trait("task", "QA-4")]
    public void Wis_never_decreases_as_engagement_grows()
    {
        // WIS's metric is PRs + reviews + issues; grow it via reviews-and-issues.
        AssertAbilityNonDecreasing(Ability.Wis, Metric.Engagement,
            (snapshot, value) => snapshot with { ReviewsAndIssues = value });
    }

    [Fact]
    [Trait("task", "QA-4")]
    public void Con_never_decreases_as_age_or_streak_grows()
    {
        AssertAbilityNonDecreasing(Ability.Con, Metric.AccountAgeDays,
            (snapshot, value) => snapshot with { AccountAgeDays = value, LongestStreakDays = 30 });
        AssertAbilityNonDecreasing(Ability.Con, Metric.LongestStreakDays,
            (snapshot, value) => snapshot with { LongestStreakDays = value, AccountAgeDays = 1000 });
    }

    [Fact]
    [Trait("task", "QA-4")]
    public void Level_never_decreases_as_contributions_or_tenure_grows()
    {
        AssertLevelNonDecreasing(Metric.Contributions,
            (snapshot, value) => snapshot with { ContributionsLastYear = value });
        AssertLevelNonDecreasing(Metric.AccountAgeDays,
            (snapshot, value) => snapshot with { AccountAgeDays = value });
    }

    private static void AssertAbilityNonDecreasing(
        Ability ability, Metric sweptMetric, Func<ProfileSnapshot, int, ProfileSnapshot> apply)
    {
        var previousValue = int.MinValue;
        var previousTier = int.MinValue;
        foreach (var v in Sweep(Calibration.CeilingFor(sweptMetric)))
        {
            var score = CharacterGenerator.Generate(apply(new ProfileSnapshot { AccountId = 1 }, v))
                .Abilities.First(a => a.Ability == ability);

            Assert.True(score.Value >= previousValue, $"{ability} score dropped at metric={v}.");
            Assert.True(score.TierIndex >= previousTier, $"{ability} tier dropped at metric={v}.");
            previousValue = score.Value;
            previousTier = score.TierIndex;
        }
    }

    private static void AssertLevelNonDecreasing(Metric sweptMetric, Func<ProfileSnapshot, int, ProfileSnapshot> apply)
    {
        var previous = int.MinValue;
        foreach (var v in Sweep(Calibration.CeilingFor(sweptMetric)))
        {
            var level = CharacterGenerator.Generate(apply(new ProfileSnapshot { AccountId = 1 }, v)).Level;
            Assert.True(level >= previous, $"Level dropped at {sweptMetric}={v}.");
            previous = level;
        }
    }

    private static ProfileSnapshot Set(ProfileSnapshot snapshot, Metric metric, int value) => metric switch
    {
        Metric.Contributions => snapshot with { ContributionsLastYear = value },
        Metric.DistinctLanguages => snapshot with { DistinctLanguages = value },
        Metric.StarsTop100 => snapshot with { StarsTop100 = value },
        Metric.Followers => snapshot with { Followers = value },
        _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, "Use an explicit apply for blended metrics."),
    };
}
