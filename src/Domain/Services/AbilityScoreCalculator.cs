using Domain.Calibration;

namespace Domain.Services;

/// <summary>
/// DOM-8 — computes the six ability scores from a snapshot (FR-010, FR-012).
///
/// Each ability derives from its assigned metric(s) only (FR-012). Five abilities
/// map a single metric through <see cref="Normalizer.Score"/>. CON blends two
/// metrics — account age and longest streak — by averaging their continuous
/// <c>f(v)</c> values and rounding exactly once (FR-013b), never averaging two
/// already-rounded scores. WIS's metric is the raw sum of PRs, reviews, and issues
/// (D-8 + D-9), normalized once.
/// </summary>
public static class AbilityScoreCalculator
{
    public static IReadOnlyList<ScoredAbility> Calculate(ProfileSnapshot snapshot, CalibrationTable calibration)
    {
        var str = Normalizer.Score(snapshot.ContributionsLastYear, calibration.CeilingFor(Metric.Contributions));
        var dex = Normalizer.Score(snapshot.DistinctLanguages, calibration.CeilingFor(Metric.DistinctLanguages));
        var intelligence = Normalizer.Score(snapshot.StarsTop100, calibration.CeilingFor(Metric.StarsTop100));
        var wis = Normalizer.Score(Engagement(snapshot), calibration.CeilingFor(Metric.Engagement));
        var cha = Normalizer.Score(snapshot.Followers, calibration.CeilingFor(Metric.Followers));

        // CON — blend continuous f(age) and f(streak), then round once (FR-013b).
        var fAge = Normalizer.Fraction(snapshot.AccountAgeDays, calibration.CeilingFor(Metric.AccountAgeDays));
        var fStreak = Normalizer.Fraction(snapshot.LongestStreakDays, calibration.CeilingFor(Metric.LongestStreakDays));
        var con = Normalizer.ScoreFromFraction((fAge + fStreak) / 2.0);

        return
        [
            new ScoredAbility(Ability.Str, str, Metric.Contributions, AbilityExplanation.For(Ability.Str, snapshot)),
            new ScoredAbility(Ability.Dex, dex, Metric.DistinctLanguages, AbilityExplanation.For(Ability.Dex, snapshot)),
            new ScoredAbility(Ability.Con, con, Metric.AccountAgeDays, AbilityExplanation.For(Ability.Con, snapshot)),
            new ScoredAbility(Ability.Int, intelligence, Metric.StarsTop100, AbilityExplanation.For(Ability.Int, snapshot)),
            new ScoredAbility(Ability.Wis, wis, Metric.Engagement, AbilityExplanation.For(Ability.Wis, snapshot)),
            new ScoredAbility(Ability.Cha, cha, Metric.Followers, AbilityExplanation.For(Ability.Cha, snapshot)),
        ];
    }

    /// <summary>WIS's raw metric: PRs + reviews + issues, each null-coalesced to 0 (FR-012, FR-013c).</summary>
    internal static int Engagement(ProfileSnapshot snapshot) =>
        Math.Max(0, snapshot.PullRequests ?? 0) + Math.Max(0, snapshot.ReviewsAndIssues ?? 0);
}
