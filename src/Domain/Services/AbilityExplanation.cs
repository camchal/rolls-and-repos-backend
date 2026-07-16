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
        Ability.Con =>
            $"{Number(snapshot.AccountAgeDays)} days on GitHub with a "
            + $"{Number(snapshot.LongestStreakDays)}-day longest streak.",
        Ability.Int => $"{Number(snapshot.StarsTop100)} stars across the top 100 starred repos.",
        Ability.Wis =>
            $"{Number(snapshot.PullRequests)} pull requests plus "
            + $"{Number(snapshot.ReviewsAndIssues)} reviews and issues in the last year.",
        Ability.Cha => $"{Number(snapshot.Followers)} followers.",
        _ => throw new ArgumentOutOfRangeException(nameof(ability), ability, "Unknown ability."),
    };
}
