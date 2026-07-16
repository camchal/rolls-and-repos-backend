namespace Domain.Tests;

public sealed class AbilityScoreCalculatorTests
{
    private static readonly CalibrationTable C = CalibrationTable.Default;
    private static readonly AbilityScoreCalculator Calc = new(C);

    private static readonly Ability[] All =
        { Ability.STR, Ability.DEX, Ability.CON, Ability.INT, Ability.WIS, Ability.CHA };

    private static int Value(IReadOnlyList<AbilityScore> scores, Ability a) =>
        scores.First(s => s.Ability == a).Value;

    // FR-013c: all metrics empty -> every score floors at 3 (never an error, Constitution IV).
    [Fact]
    [Trait("task", "QA-3")]
    public void Empty_metrics_floor_every_score_at_three()
    {
        Assert.All(Calc.Calculate(Zero()), s => Assert.Equal(3, s.Value));
        Assert.All(Calc.Calculate(AllNull()), s => Assert.Equal(3, s.Value));
    }

    // FR-013: each metric at its Cmax -> that score reaches 20.
    [Fact]
    [Trait("task", "QA-2")]
    public void Each_metric_at_cmax_reaches_twenty()
    {
        Assert.All(Calc.Calculate(Maxed()), s => Assert.Equal(20, s.Value));
    }

    // FR-012: a score derives from ITS metric only — boosting one lifts only that score.
    [Theory]
    [Trait("task", "QA-2")]
    [InlineData(Ability.STR)]
    [InlineData(Ability.DEX)]
    [InlineData(Ability.CON)]
    [InlineData(Ability.INT)]
    [InlineData(Ability.WIS)]
    [InlineData(Ability.CHA)]
    public void Each_score_responds_only_to_its_own_metric(Ability ability)
    {
        var scores = Calc.Calculate(BoostOnly(ability));
        Assert.True(Value(scores, ability) > 3, $"{ability} should rise above the floor");
        foreach (var other in All)
        {
            if (other != ability)
            {
                Assert.Equal(3, Value(scores, other));
            }
        }
    }

    // FR-030: every score carries its driving-metric label and a non-empty explanation.
    [Fact]
    [Trait("task", "QA-2")]
    public void Every_score_is_explained()
    {
        foreach (var s in Calc.Calculate(Maxed()))
        {
            Assert.False(string.IsNullOrWhiteSpace(s.DrivingMetric));
            Assert.False(string.IsNullOrWhiteSpace(s.Explanation));
        }
    }

    // FR-013b: CON blends the two continuous curves, then rounds ONCE — it must not average two
    // already-rounded sub-scores. Search for an input where the two methods disagree, then assert
    // the calculator uses blend-first.
    [Fact]
    [Trait("task", "QA-2")]
    public void Con_blends_continuous_curves_before_rounding()
    {
        for (var age = 0; age <= 2000; age++)
        {
            for (var streak = 0; streak <= 365; streak++)
            {
                var curveAge = Normalizer.Curve(age, C.AccountAgeDays);
                var curveStreak = Normalizer.Curve(streak, C.LongestStreakDays);
                var blendFirst = Normalizer.ToScore((curveAge + curveStreak) / 2d);
                var averageOfRounded = (int)Math.Round(
                    (Normalizer.ToScore(curveAge) + Normalizer.ToScore(curveStreak)) / 2d,
                    MidpointRounding.AwayFromZero);
                if (blendFirst == averageOfRounded)
                {
                    continue;
                }

                var con = Value(Calc.Calculate(Zero() with { AccountAgeDays = age, LongestStreakDays = streak }), Ability.CON);
                Assert.Equal(blendFirst, con);
                Assert.NotEqual(averageOfRounded, con);
                return; // discriminating case proven; done
            }
        }

        Assert.Fail("No input distinguished blend-first from average-of-rounded; the test is not discriminating.");
    }

    private static ProfileSnapshot Zero() => new(1, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static ProfileSnapshot AllNull() => new(1, null, null, null, null, null, null, null, null, null);

    private static ProfileSnapshot Maxed() => new(
        AccountId: 2,
        ContributionsLast12Months: (int)C.Contributions,
        DistinctLanguageCount: (int)C.DistinctLanguages,
        AccountAgeDays: (int)C.AccountAgeDays,
        LongestStreakDays: (int)C.LongestStreakDays,
        TopRepoStarSum: C.Stars,
        PullRequestsLast12Months: (int)C.WisActivity,
        ReviewsLast12Months: 0,
        IssuesLast12Months: 0,
        Followers: (int)C.Followers);

    private static ProfileSnapshot BoostOnly(Ability ability) => ability switch
    {
        Ability.STR => Zero() with { ContributionsLast12Months = (int)C.Contributions },
        Ability.DEX => Zero() with { DistinctLanguageCount = (int)C.DistinctLanguages },
        Ability.CON => Zero() with { AccountAgeDays = (int)C.AccountAgeDays, LongestStreakDays = (int)C.LongestStreakDays },
        Ability.INT => Zero() with { TopRepoStarSum = C.Stars },
        Ability.WIS => Zero() with { PullRequestsLast12Months = (int)C.WisActivity },
        Ability.CHA => Zero() with { Followers = (int)C.Followers },
        _ => Zero(),
    };
}
