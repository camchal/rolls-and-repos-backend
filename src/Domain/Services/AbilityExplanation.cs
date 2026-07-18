using System.Globalization;

namespace Domain.Services;

/// <summary>
/// DOM-9 — per-ability explanation text (FR-016, FR-030). Every string is built
/// from a fixed template with <see cref="CultureInfo.InvariantCulture"/>, so number
/// formatting (grouping separators) is locale-independent and byte-stable across
/// machines and cultures — never the ambient culture.
/// </summary>
internal static class AbilityExplanation
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Invariant, grouped, non-negative rendering of a possibly-null metric.</summary>
    private static string Number(int? value) => (value is > 0 ? value.Value : 0).ToString("N0", Invariant);

    public static string For(Ability ability, ProfileSnapshot snapshot) => ability switch
    {
        Ability.Str => $"{Number(snapshot.ContributionsLastYear)} contributions in the last year.",
        Ability.Dex => $"{Number(snapshot.DistinctLanguages)} distinct primary languages used.",

        // CON degrades to age-only when the streak is unmeasurable (FR-018): say so, and
        // never render a phantom "0-day streak" that would read as a measured zero.
        Ability.Con => snapshot.EngagementUnmeasurable
            ? $"{Number(snapshot.AccountAgeDays)} days on GitHub; the contribution streak is beyond "
                + "GitHub's measurement limit, so Constitution is from account age alone."
            : snapshot.StreakAtMeasurableLimit
                ? $"{Number(snapshot.AccountAgeDays)} days on GitHub with an eternal contribution streak "
                    + "that runs past GitHub's one-year measurement window."
                : $"{Number(snapshot.AccountAgeDays)} days on GitHub with a "
                    + $"{Number(snapshot.LongestStreakDays)}-day longest streak.",

        Ability.Int => $"{Number(snapshot.StarsTop100)} stars across the top 100 starred repos.",

        // WIS beyond measure (FR-017): an honest, non-empty explanation (FR-030) — never the
        // false "0 pull requests" that would insult a prolific maintainer (Constitution IV).
        Ability.Wis => snapshot.EngagementUnmeasurable
            ? "Pull requests, reviews, and issues are beyond GitHub's measurement limit for this account."
            : $"{Number(snapshot.PullRequests)} pull requests plus "
                + $"{Number(snapshot.ReviewsAndIssues)} reviews and issues in the last year.",

        Ability.Cha => $"{Number(snapshot.Followers)} followers.",
        _ => throw new ArgumentOutOfRangeException(nameof(ability), ability, "Unknown ability."),
    };
}
