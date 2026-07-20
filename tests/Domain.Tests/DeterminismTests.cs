using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Domain;
using Domain.Entities;

namespace Domain.Tests;

/// <summary>
/// QA-5 / DOM-9 - determinism (FR-041, NFR-005) and locale-independence (FR-016).
/// The same snapshot always produces a byte-identical sheet, and derivation is
/// unaffected by the ambient culture because explanations use the invariant culture.
/// </summary>
public sealed class DeterminismTests
{
    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly ProfileSnapshot Sample = new()
    {
        AccountId = 5,
        ContributionsLastYear = 3232,
        DistinctLanguages = 9,
        AccountAgeDays = 3432,
        LongestStreakDays = 127,
        StarsTop100 = 2005,
        PullRequests = 259,
        ReviewsAndIssues = 331,
        Followers = 364,
    };

    private static string Serialize(CharacterSheet sheet) => JsonSerializer.Serialize(sheet, Json);

    [Fact]
    [Trait("task", "QA-5")]
    public void The_same_snapshot_produces_a_byte_identical_sheet()
    {
        var first = Serialize(CharacterGenerator.Generate(Sample));
        var second = Serialize(CharacterGenerator.Generate(Sample));

        Assert.Equal(first, second);
    }

    [Theory]
    [Trait("task", "QA-5")]
    [Trait("task", "DOM-9")]
    [InlineData("tr-TR")] // dotted/dotless i and comma decimal separator
    [InlineData("de-DE")] // '.' as grouping separator
    [InlineData("ar-SA")] // non-Latin digits in the ambient culture
    public void Derivation_is_byte_identical_regardless_of_ambient_culture(string culture)
    {
        var invariant = Serialize(CharacterGenerator.Generate(Sample));

        var underCulture = WithCulture(new CultureInfo(culture), () => Serialize(CharacterGenerator.Generate(Sample)));

        Assert.Equal(invariant, underCulture);
    }

    [Fact]
    [Trait("task", "DOM-9")]
    public void Explanations_are_present_for_every_ability_and_name_their_metric_values()
    {
        var sheet = CharacterGenerator.Generate(Sample);

        Assert.All(sheet.Abilities, ability => Assert.False(string.IsNullOrWhiteSpace(ability.Explanation)));

        // Invariant grouping separators, so numbers read the same everywhere (FR-016).
        Assert.Contains("3,232 contributions", Single(sheet, Ability.Str).Explanation);
        Assert.Contains("364 followers", Single(sheet, Ability.Cha).Explanation);
    }

    private static AbilityScore Single(CharacterSheet sheet, Ability ability) =>
        sheet.Abilities.First(a => a.Ability == ability);

    private static T WithCulture<T>(CultureInfo culture, Func<T> action)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            return action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUiCulture;
        }
    }
}
