using System.Globalization;

namespace Domain;

/// <summary>
/// DOM-9 — per-ability explanation text (FR-016, FR-030). Every number is formatted with
/// <see cref="CultureInfo.InvariantCulture"/> so output is locale-independent and
/// fixture-stable (byte-identical under any culture).
/// </summary>
public static class Explanations
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Short label naming the driving metric (FR-030).</summary>
    public static string MetricLabel(Ability ability) => ability switch
    {
        Ability.STR => "Contributions (last 12 mo.)",
        Ability.DEX => "Distinct languages",
        Ability.CON => "Account age + longest streak",
        Ability.INT => "Stars across top repos",
        Ability.WIS => "PRs, reviews & issues (last 12 mo.)",
        Ability.CHA => "Followers",
        _ => string.Empty,
    };

    /// <summary>One-line, locale-independent explanation of what drove the score.</summary>
    public static string Describe(Ability ability, ProfileSnapshot s) => ability switch
    {
        Ability.STR => $"{N(s.ContributionsLast12Months)} contributions in the last 12 months",
        Ability.DEX => $"{N(s.DistinctLanguageCount)} distinct languages used",
        Ability.CON => $"{N(s.AccountAgeDays)} days on GitHub with a {N(s.LongestStreakDays)}-day longest streak",
        Ability.INT => $"{N(s.TopRepoStarSum)} stars across top repositories",
        Ability.WIS => $"{N(Sum(s.PullRequestsLast12Months, s.ReviewsLast12Months, s.IssuesLast12Months))} PRs, reviews & issues in the last 12 months",
        Ability.CHA => $"{N(s.Followers)} followers",
        _ => string.Empty,
    };

    private static string N(long? value) => (value is > 0 ? value.Value : 0L).ToString("N0", Inv);

    private static long Sum(params int?[] values)
    {
        var total = 0L;
        foreach (var v in values) total += v is > 0 ? v.Value : 0;
        return total;
    }
}
