using Domain;
using Domain.Services;

namespace Domain.Tests;

/// <summary>
/// FR-017 / FR-018 / FR-024 - the resource-limit degraded derivation path. When
/// contribution detail is unmeasurable, WIS is "beyond measure" (excluded from class/rank)
/// and CON is derived from account age alone. These tests pin the load-bearing invariants
/// the architecture council required: the flag is authoritative, exclusion is by flag not
/// value, explanations stay honest, and the path is deterministic and monotonic.
/// </summary>
public sealed class UnmeasurableDerivationTests
{
    [Fact]
    [Trait("task", "FR-017")]
    public void The_flag_is_authoritative_and_ignores_any_engagement_field_values()
    {
        // engagementUnmeasurable is set, but the engagement fields carry values that - if the
        // calculator ever read them - would make WIS 20 and pull the streak into CON. It must not.
        var withStaleValues = new ProfileSnapshot
        {
            AccountId = 1,
            ContributionsLastYear = 300,
            DistinctLanguages = 5,
            AccountAgeDays = 1000,
            StarsTop100 = 800,
            Followers = 1200,
            EngagementUnmeasurable = true,
            PullRequests = 2500,
            ReviewsAndIssues = 2500,
            LongestStreakDays = 365,
        };
        var withNulls = withStaleValues with
        {
            PullRequests = null,
            ReviewsAndIssues = null,
            LongestStreakDays = null,
        };

        var a = CharacterGenerator.Generate(withStaleValues);
        var b = CharacterGenerator.Generate(withNulls);

        Assert.Equal(b.Abilities, a.Abilities); // identical - the stale fields were never read
        Assert.Equal(b.Class, a.Class);

        var wis = a.Abilities.Single(x => x.Ability == Ability.Wis);
        Assert.True(wis.Unmeasurable);
        Assert.Equal(3, wis.Value); // sentinel - NOT the 20 the stale engagement would yield

        var con = a.Abilities.Single(x => x.Ability == Ability.Con);
        Assert.True(con.Partial);
        Assert.Equal(16, con.Value); // age-only (age 1000, v2 Cmax) - NOT the ~18 that blending the stale 365-day streak would give
    }

    [Fact]
    [Trait("task", "FR-024")]
    public void Highest_ability_excludes_unmeasurable_abilities_by_flag_not_value()
    {
        // WIS holds the highest value here, but it is unmeasurable and must be excluded, so the
        // class comes from the top MEASURABLE ability (INT). Guards the "global-max-then-skip" crash.
        var scores = new List<ScoredAbility>
        {
            new(Ability.Str, 10, Metric.Contributions, "x"),
            new(Ability.Dex, 10, Metric.DistinctLanguages, "x"),
            new(Ability.Con, 10, Metric.AccountAgeDays, "x"),
            new(Ability.Int, 15, Metric.StarsTop100, "x"),
            new(Ability.Wis, 20, Metric.Engagement, "x", Unmeasurable: true),
            new(Ability.Cha, 10, Metric.Followers, "x"),
        };

        Assert.Equal(Ability.Int, ClassAssigner.HighestAbility(scores));
    }

    [Fact]
    [Trait("task", "FR-030")]
    public void Unmeasurable_explanations_are_honest_never_a_false_zero()
    {
        var sheet = CharacterGenerator.Generate(
            new ProfileSnapshot { AccountId = 1, AccountAgeDays = 2000, EngagementUnmeasurable = true });

        var wis = sheet.Abilities.Single(a => a.Ability == Ability.Wis);
        Assert.Contains("beyond", wis.Explanation, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("0 pull requests", wis.Explanation);

        var con = sheet.Abilities.Single(a => a.Ability == Ability.Con);
        Assert.Contains("age alone", con.Explanation, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("0-day", con.Explanation);
    }

    [Fact]
    [Trait("task", "FR-041")]
    public void Degraded_derivation_is_deterministic()
    {
        var snapshot = new ProfileSnapshot
        {
            AccountId = 7,
            ContributionsLastYear = 1000,
            DistinctLanguages = 3,
            AccountAgeDays = 1500,
            StarsTop100 = 500,
            Followers = 800,
            EngagementUnmeasurable = true,
        };

        Assert.Equal(
            CharacterGenerator.Generate(snapshot).Abilities,
            CharacterGenerator.Generate(snapshot).Abilities);
    }

    [Fact]
    [Trait("task", "FR-013d")]
    public void Degraded_con_is_monotonic_non_decreasing_in_account_age()
    {
        var previous = 0;
        for (var age = 0; age <= 6000; age += 250)
        {
            var con = CharacterGenerator
                .Generate(new ProfileSnapshot { AccountId = 1, AccountAgeDays = age, EngagementUnmeasurable = true })
                .Abilities.Single(a => a.Ability == Ability.Con).Value;

            Assert.True(con >= previous, $"CON dropped at age {age} (from {previous} to {con}).");
            previous = con;
        }
    }
}
