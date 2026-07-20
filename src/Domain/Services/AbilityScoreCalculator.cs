using Domain.Calibration;

namespace Domain.Services;

/// <summary>
/// DOM-8 - computes the six ability scores from a snapshot (FR-010, FR-012).
///
/// Each ability derives from its assigned metric(s) only (FR-012). Five abilities
/// map a single metric through <see cref="Normalizer.Score"/>. CON blends two
/// metrics - account age and longest streak - by averaging their continuous
/// <c>f(v)</c> values and rounding exactly once (FR-013b), never averaging two
/// already-rounded scores. WIS's metric is the raw sum of PRs, reviews, and issues
/// (D-8 + D-9), normalized once.
/// </summary>
public static class AbilityScoreCalculator
{
    /// <summary>
    /// The value carried by an unmeasurable ability (FR-017). The score floor: unmeasurable
    /// abilities are excluded from class/rank, but a safe low sentinel means that even if a
    /// consumer forgot to honour the flag it could never inflate the class or rank.
    /// </summary>
    internal const int UnmeasurableValue = 3;

    public static IReadOnlyList<ScoredAbility> Calculate(ProfileSnapshot snapshot, CalibrationTable calibration)
    {
        var str = Normalizer.Score(snapshot.ContributionsLastYear, calibration.CeilingFor(Metric.Contributions));
        var dex = Normalizer.Score(snapshot.DistinctLanguages, calibration.CeilingFor(Metric.DistinctLanguages));
        var intelligence = Normalizer.Score(snapshot.StarsTop100, calibration.CeilingFor(Metric.StarsTop100));
        var cha = Normalizer.Score(snapshot.Followers, calibration.CeilingFor(Metric.Followers));

        var fAge = Normalizer.Fraction(snapshot.AccountAgeDays, calibration.CeilingFor(Metric.AccountAgeDays));

        ScoredAbility con;
        ScoredAbility wis;
        if (snapshot.EngagementUnmeasurable)
        {
            // Contribution detail (PRs/reviews/issues + the daily streak) exceeded GitHub's
            // per-query resource limit (DR-005). Never score from a phantom 0: CON degrades to
            // account age alone (Partial, FR-018) and WIS is beyond measure (Unmeasurable, FR-017).
            con = new ScoredAbility(
                Ability.Con, Normalizer.ScoreFromFraction(fAge), Metric.AccountAgeDays,
                AbilityExplanation.For(Ability.Con, snapshot), Partial: true);
            wis = new ScoredAbility(
                Ability.Wis, UnmeasurableValue, Metric.Engagement,
                AbilityExplanation.For(Ability.Wis, snapshot), Unmeasurable: true);
        }
        else
        {
            // CON - blend continuous f(age) and f(streak), then round once (FR-013b). A streak that
            // fills the whole window is "eternal" (FR-019): its true length is unmeasurable, so it
            // enters CON at the maximum and CON is flagged. Everyone else's streak is scored by the
            // normal curve, unchanged.
            var fStreak = snapshot.StreakAtMeasurableLimit
                ? 1.0
                : Normalizer.Fraction(snapshot.LongestStreakDays, calibration.CeilingFor(Metric.LongestStreakDays));
            con = new ScoredAbility(
                Ability.Con, Normalizer.ScoreFromFraction((fAge + fStreak) / 2.0), Metric.AccountAgeDays,
                AbilityExplanation.For(Ability.Con, snapshot), Eternal: snapshot.StreakAtMeasurableLimit);
            wis = new ScoredAbility(
                Ability.Wis, Normalizer.Score(Engagement(snapshot), calibration.CeilingFor(Metric.Engagement)),
                Metric.Engagement, AbilityExplanation.For(Ability.Wis, snapshot));
        }

        return
        [
            new ScoredAbility(Ability.Str, str, Metric.Contributions, AbilityExplanation.For(Ability.Str, snapshot)),
            new ScoredAbility(Ability.Dex, dex, Metric.DistinctLanguages, AbilityExplanation.For(Ability.Dex, snapshot)),
            con,
            new ScoredAbility(Ability.Int, intelligence, Metric.StarsTop100, AbilityExplanation.For(Ability.Int, snapshot)),
            wis,
            new ScoredAbility(Ability.Cha, cha, Metric.Followers, AbilityExplanation.For(Ability.Cha, snapshot)),
        ];
    }

    /// <summary>WIS's raw metric: PRs + reviews + issues, each null-coalesced to 0 (FR-012, FR-013c).</summary>
    internal static int Engagement(ProfileSnapshot snapshot) =>
        Math.Max(0, snapshot.PullRequests ?? 0) + Math.Max(0, snapshot.ReviewsAndIssues ?? 0);
}
