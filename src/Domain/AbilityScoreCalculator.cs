namespace Domain;

/// <summary>
/// DOM-8 — computes the six ability scores from a snapshot (FR-010, FR-012). Each score derives
/// from exactly one metric (FR-012); CON blends two metrics by averaging their continuous curve
/// values and rounding once — never averaging two already-rounded scores (FR-013b). Explanations
/// (FR-030) are attached here. Pure and deterministic. TierIndex is left 0 for <see cref="RankCalculator"/>.
/// </summary>
public sealed class AbilityScoreCalculator
{
    private readonly CalibrationTable _c;

    public AbilityScoreCalculator(CalibrationTable calibration) => _c = calibration;

    public IReadOnlyList<AbilityScore> Calculate(ProfileSnapshot s)
    {
        var str = Normalizer.Score(s.ContributionsLast12Months, _c.Contributions);
        var dex = Normalizer.Score(s.DistinctLanguageCount, _c.DistinctLanguages);

        // CON (FR-013b): average the two continuous curves, then round once.
        var conCurve = (Normalizer.Curve(s.AccountAgeDays, _c.AccountAgeDays)
                        + Normalizer.Curve(s.LongestStreakDays, _c.LongestStreakDays)) / 2d;
        var con = Normalizer.ToScore(conCurve);

        var intel = Normalizer.Score(s.TopRepoStarSum, _c.Stars);

        var wisActivity = Sum(s.PullRequestsLast12Months, s.ReviewsLast12Months, s.IssuesLast12Months);
        var wis = Normalizer.Score(wisActivity, _c.WisActivity);

        var cha = Normalizer.Score(s.Followers, _c.Followers);

        return new[]
        {
            Make(Ability.STR, str, s),
            Make(Ability.DEX, dex, s),
            Make(Ability.CON, con, s),
            Make(Ability.INT, intel, s),
            Make(Ability.WIS, wis, s),
            Make(Ability.CHA, cha, s),
        };
    }

    private static AbilityScore Make(Ability ability, int value, ProfileSnapshot s) =>
        new(ability, value, Explanations.MetricLabel(ability), Explanations.Describe(ability, s));

    private static long Sum(params int?[] values)
    {
        var total = 0L;
        foreach (var v in values) total += v is > 0 ? v.Value : 0;
        return total;
    }
}
